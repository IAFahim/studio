using System;
using System.IO;
using System.Linq;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using global::Unity.Scenes;
using global::Unity.Scenes.Editor;
using Float3 = Tl.Mathematics.float3;

namespace Py.Timeline
{
    public static class PyPostDemo
    {
        public const string Folder = "Assets/PyPostTimeline";
        public const string Stage = Folder + "/Puff Post.unity";
        public const string Actors = Folder + "/Air Mail.unity";
        public const int Ticks = 240;
        public const int Squeeze = 76;
        public const int Late = 92;
        public const int Span = 48;
        public static bool IsBuilt => File.Exists(Stage) && File.Exists(Actors);

        [MenuItem("Studio/Build Py Post Demo", priority = 28)]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMissing();
            var owner = OpenForEditing();
            if (Application.isBatchMode) return;
            Selection.activeGameObject = owner.gameObject;
            var view = SceneView.lastActiveSceneView;
            if (view && Camera.main)
            {
                view.LookAt(PostLook.Focus, Camera.main.transform.rotation, PyTimelineDemo.Framing(view, 4.4f), true, true);
                view.sceneLighting = true;
                view.drawGizmos = true;
            }
            TimelineEditor.GetOrCreateWindow().SetTimeline(owner);
        }

        public static PlayableDirector OpenForEditing()
        {
            if (!SceneManager.GetSceneByPath(Stage).isLoaded) EditorSceneManager.OpenScene(Stage);
            var host = SceneManager.GetSceneByPath(Stage).GetRootGameObjects().Select(g => g.GetComponent<SubScene>()).Single(s => s);
            if (!host.IsLoaded) SubSceneUtility.EditScene(host);
            return host.EditingScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayableDirector>())
                .Single(d => d.GetComponent<PyTimelinePresets>());
        }

        public static void BuildMissing()
        {
            if (IsBuilt) return;
            if (File.Exists(Stage) || File.Exists(Actors))
                throw new InvalidOperationException("One Puff Post scene exists. Move the demo folder aside before rebuilding the pair.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "PyPostTimeline");
            var look = new PostLook();
            var course = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Puff Post");
            root.AddComponent<PyTimelineScene>().ShowShapes = false;
            var settings = ScriptableObject.CreateInstance<PyWorldAsset>();
            settings.Gravity = new Vector3(0, -6, 0);
            settings.Capacity = 64;
            root.GetComponent<PyWorldAuthoring>().Settings = Store(settings, "Harbour gravity");

            GameObject Actor(string label, float x, float y, float z = 0)
            {
                var go = new GameObject(label);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(x, y, z);
                return go;
            }

            GameObject Box(string label, float x, float y, float width, float height, float z = 0)
            {
                var go = Actor(label, x, y, z);
                go.AddComponent<PyBodyAuthoring>().Body = Block(label, width, height, z != 0);
                return go;
            }

            var fish = Actor("Finn   ·   Edit my Timeline", -6, 1.03f);
            fish.AddComponent<PyBodyAuthoring>().Body = Sphere("Puffed up", 0.72f);
            var palette = fish.AddComponent<PyTimelinePresets>();
            palette.Presets = new[] { Sphere("Letter size", 0.31f) };
            palette.Visuals = new[] { look.Fish(fish, false), look.Fish(fish, true) };
            var express = Score(fish, "Special delivery");
            Track(express, "Impulse", "Leave the pier", 12, 8, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(4.2f, 0, 0) });
            Track(express, "Shape", "Fold at 76", Squeeze, Span, new Py_Timeline_ShapeClip_TlData { Preset = 1 });
            var gust = Score(null, "Updraft");
            TlInspectorModel.SetSettings(gust, TlEnd.Stop, null, 1);
            Track(gust, "Force", "Lift while inside", 0, Ticks, new Py_Timeline_ForceClip_TlData { Newtons = new Float3(0, 11, 0) });
            fish.AddComponent<TlAlsoPlays>().Timelines.Add(gust);

            look.Pier(Box("Launch pier", -4.8f, 0, 4.4f, 0.6f), 4.4f, false);
            var wind = Actor("Updraft   ·   Enter and exit", -3.5f, 2.5f).AddComponent<PyContactCueAuthoring>();
            wind.Sensor = Block("Fan sensor", 1.2f, 5);
            wind.Rules = new[]
            {
                new PyContactCueRule { Timeline = gust, Receiver = PyContactReceiver.Other, OnlyOther = fish },
                new PyContactCueRule { Timeline = gust, Action = PyContactAction.Stop, When = PyContactMoment.Exit, Receiver = PyContactReceiver.Other, OnlyOther = fish },
                new PyContactCueRule { Action = PyContactAction.Signal, SignalId = 31, OnlyOther = fish, When = PyContactMoment.Enter | PyContactMoment.Exit }
            };
            look.Air(wind.gameObject);
            look.Returns(Box("Return tray", -1.25f, 0, 2.7f, 0.6f));
            look.Postbox(Box("Lower roller", 0, 1.32f, 0.62f, 2.04f), false);
            look.Postbox(Box("Upper roller", 0, 4.24f, 0.62f, 1.68f), true);
            look.Pier(Box("Delivery pier", 4.5f, 0, 4.4f, 0.6f), 4.4f, true);
            var bell = Box("Doorbell", 6.45f, 1.25f, 0.36f, 1.9f);
            look.Bell(bell);
            var fan = Box("Fan blades", -3.5f, -0.35f, 1, 1, -1.05f);
            look.Fan(fan);
            Track(Score(fan, "Fan speed"), "Rotate", "Spin five times", 0, Ticks,
                new Py_Timeline_PlatformRotateClip_TlData { ToDegrees = new Float3(0, 0, -1800), Hold = true });
            var flag = Box("Delivery flag", 5.42f, 1.1f, 0.2f, 0.5f, 1.15f);
            look.Flag(flag);
            var raise = Score(flag, "Raise the flag", false);
            Track(raise, "Move", "Mail received", 0, 22,
                new Py_Timeline_PlatformMoveClip_TlData { ToOffset = new Float3(0, 2, 0), Hold = true });
            bell.AddComponent<PyContactCueAuthoring>().Rules = new[]
            {
                new PyContactCueRule { Action = PyContactAction.Signal, SignalId = 77, OnlyOther = fish, Contacts = PyContactType.Collision },
                new PyContactCueRule { Timeline = raise, Receiver = PyContactReceiver.Target, Target = flag, OnlyOther = fish, Contacts = PyContactType.Collision }
            };

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(course, Actors)) throw new IOException(Actors);
            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            look.Stage();
            var host = new GameObject("Air Mail").AddComponent<SubScene>();
            host.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(Actors);
            host.AutoLoadScene = true;
            if (!EditorSceneManager.SaveScene(stage, Stage)) throw new IOException(Stage);
            string guide = Folder + "/README.md";
            if (!File.Exists(guide))
            {
                File.WriteAllText(guide, "# Puff Post\n\nOpen **Studio > Build Py Post Demo**. Turn on Timeline Preview for Finn and scrub **Special delivery** at 60 Hz. Press Play to run the same route in ECS.\n\n" +
                    "## Deliver a letter\n\nDrag **Fold at 76** to start on frame **92**. At 100 Finn has bounced off the slot. At 200 he is in the return tray and the flag is down. Move the same clip back to **76** and scrub again. Finn fits through the slot at 100, puffs back up at 124 and rings the doorbell.\n\n" +
                    "- **Finn** has a sphere of radius 0.72 m. The Shape clip selects preset 1, a 0.31 m sphere, for 48 frames. Turn on **Show Shapes** on Puff Post to compare both against the 1.06 m gap.\n" +
                    "- **Updraft** starts an 11 N Force on Enter and stops it on Exit. Watch signal 31 at frames 29 and 67. Each Timeline action takes effect one step later. Try changing the Force on **Updraft** and check the flight path.\n" +
                    "- **Doorbell** emits signal 77 on a solid hit and starts **Raise the flag** on the flag actor. The flag stays down if delivery fails. The spinning fan is decorative. The trigger supplies the lift.\n");
                AssetDatabase.ImportAsset(guide);
            }
            AssetDatabase.SaveAssets();
        }

        static PyBodyAsset Sphere(string label, float radius)
        {
            var asset = ScriptableObject.CreateInstance<PyBodyAsset>();
            asset.Shape = PyShapeKind.Sphere;
            asset.Radius = radius;
            asset.Friction = asset.Restitution = asset.LinearDamping = 0;
            return Store(asset, label);
        }

        static PyBodyAsset Block(string label, float width, float height, bool prop = false)
        {
            var asset = ScriptableObject.CreateInstance<PyBodyAsset>();
            asset.Mode = prop ? PyBodyMode.Kinematic : PyBodyMode.Static;
            asset.BoxSize = new Vector3(width, height, prop ? 0.2f : 2);
            asset.Friction = asset.Restitution = 0;
            if (prop)
            {
                asset.Response = CollisionResponse.None;
                asset.CollidesWith = 0;
            }
            return Store(asset, label);
        }

        static TimelineAsset Score(GameObject actor, string name, bool auto = true)
        {
            var timeline = TlTimelines.CreateAsset();
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = Ticks / 60d;
            Store(timeline, name, ".playable");
            if (!actor) return timeline;
            var owner = actor.AddComponent<PlayableDirector>();
            owner.playableAsset = timeline;
            owner.playOnAwake = auto;
            owner.extrapolationMode = DirectorWrapMode.Hold;
            return timeline;
        }

        static void Track(TimelineAsset timeline, string name, string title, int start, int length, TlClipData data)
        {
            var track = timeline.CreateTrack<TlTrack>(null, name);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            clip.displayName = title;
            clip.start = start / 60d;
            clip.duration = (start + length) / 60d - clip.start;
            ((TlClip)clip.asset).Data = data;
            EditorUtility.SetDirty(clip.asset);
            EditorUtility.SetDirty(track);
            EditorUtility.SetDirty(timeline);
        }

        internal static T Store<T>(T value, string name, string extension = ".asset") where T : UnityEngine.Object
        {
            value.name = name;
            AssetDatabase.CreateAsset(value, AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + name + extension));
            return value;
        }
    }
}
