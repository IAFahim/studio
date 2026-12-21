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

namespace Py.Timeline
{
    public static class PyJointDemo
    {
        public const string Folder = "Assets/PyJointTimeline";
        public const string Stage = Folder + "/Clockwork Cascade.unity";
        public const string Actors = Folder + "/Pendulum Bodies.unity";
        public const int Ticks = 300;
        public const int TileCount = 10;
        public static bool IsBuilt => File.Exists(Stage) && File.Exists(Actors);

        [MenuItem("Studio/Build Py Joint Demo", priority = 25)]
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
                view.LookAt(JointLook.Focus, Camera.main.transform.rotation, PyTimelineDemo.Framing(view, 4.4f), true, true);
                view.sceneLighting = true;
                view.drawGizmos = true;
            }
            TimelineEditor.GetOrCreateWindow().SetTimeline(owner);
        }

        public static PlayableDirector OpenForEditing()
        {
            if (!SceneManager.GetSceneByPath(Stage).isLoaded) EditorSceneManager.OpenScene(Stage);
            var root = SceneManager.GetSceneByPath(Stage).GetRootGameObjects().Select(g => g.GetComponent<SubScene>()).Single(s => s);
            if (!root.IsLoaded) SubSceneUtility.EditScene(root);
            return root.EditingScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayableDirector>()).First(d => d.playOnAwake);
        }

        public static void BuildMissing()
        {
            if (IsBuilt) return;
            if (File.Exists(Stage) || File.Exists(Actors))
                throw new InvalidOperationException("One Clockwork Cascade scene already exists. Move the demo folder aside before rebuilding the pair.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "PyJointTimeline");
            var look = new JointLook();
            var objects = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Clockwork Cascade");
            root.AddComponent<PyTimelineScene>().ShowShapes = false;
            var config = ScriptableObject.CreateInstance<PyWorldAsset>();
            config.Capacity = 64;
            config.SolverIterations = 8;
            config.Substeps = 2;
            root.GetComponent<PyWorldAuthoring>().Settings = Store(config, "Clockwork settings");

            var floor = Profile("Stage", new Vector3(13.8f, 0.5f, 2.9f), 0f, 1f, 0.04f);
            var axle = Profile("Pivot", Vector3.one * 0.45f, 0f, 0.2f, 0.01f, true);
            var bob = Profile("Brass bob", Vector3.one * 0.94f, 1.5f, 0.32f, 0.1f, true);
            var tile = Profile("Domino", new Vector3(0.24f, 1.82f, 0.75f), 0.44f, 0.9f, 0.06f);
            var baseplate = Body(root.transform, "01   Deck", floor, 0, -0.25f);
            var pivot = Body(root.transform, "02   Pivot", axle, -2.5f, 3.92f);
            var driver = Body(root.transform, "03   Pendulum   ·   Edit my Timeline", bob, -2.5f, 0.92f);
            look.Deck(baseplate.transform);
            look.Dial(pivot.transform);
            look.Pendulum(driver.transform);
            for (int i = 0; i < TileCount; i++)
            {
                var domino = Body(root.transform, $"Domino   {i + 1:D2}", tile, -0.14f + i * 0.61f, 0.916f);
                look.Tile(domino.transform, i);
            }

            var hinge = driver.gameObject.AddComponent<PyJointAuthoring>();
            hinge.Kind = PyJointKind.Hinge;
            hinge.BodyA = pivot;
            hinge.BodyB = driver;
            hinge.AnchorB = Vector3.up * 3;
            hinge.AxisA = hinge.AxisB = Vector3.forward;
            hinge.ReferenceA = hinge.ReferenceB = Vector3.up;
            var director = driver.gameObject.AddComponent<PlayableDirector>();
            director.playOnAwake = true;
            director.playableAsset = Score();
            director.extrapolationMode = DirectorWrapMode.Hold;
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(objects, Actors)) throw new IOException(Actors);

            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            look.Stage();
            var host = new GameObject("Pendulum Bodies").AddComponent<SubScene>();
            host.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(Actors);
            host.AutoLoadScene = true;
            if (!EditorSceneManager.SaveScene(stage, Stage)) throw new IOException(Stage);
            File.WriteAllText(Folder + "/README.md", "# Clockwork Cascade\n\nChoose **Studio > Build Py Joint Demo**. Select the pendulum, enable Timeline Preview and scrub through five seconds at 60 Hz. Disable Preview to restore the scene. Play runs the same joint in ECS.\n\n" +
                "- Frame 10 sets the hinge stops and starts winding the motor. Hold leaves the stops in effect after the Limits clip.\n" +
                "- Frame 60 hands the drive to a servo. The pendulum hits the first domino near frame 99. The second Servo clip returns it toward centre.\n" +
                "- Frame 216 turns off Enabled and releases the hub. Hold keeps it detached until Reset restores the original joint at frame 236.\n\n" +
                "Try reducing the Limits maximum from 41° to 20° and scrub again. The bob now falls short. Restore 41° to knock over the row. The hinge joins the static pivot to the brass sphere. Its rod is visual. Change the three metre Anchor B offset and pivot height together when resizing it.\n");
            AssetDatabase.ImportAsset(Folder + "/README.md");
            AssetDatabase.SaveAssets();
        }

        static TimelineAsset Score()
        {
            var timeline = TlTimelines.CreateAsset();
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = Ticks / 60d;
            Store(timeline, "Wind and strike", ".playable");
            Add(timeline, "Limits", "Hold the two stops", 10, 30,
                new Py_Timeline_JointLimitsClip_TlData { Minimum = -55, Maximum = 41, Hold = true });
            Add(timeline, "Motor", "Wind to the left", 10, 50,
                new Py_Timeline_JointMotorClip_TlData { Speed = -118, MaxEffort = 110 });
            var strike = Add(timeline, "Servo", "Strike the first domino", 60, 70,
                new Py_Timeline_JointServoClip_TlData { Target = 45, Stiffness = 140, Damping = 16, MaxEffort = 85 });
            Clip(strike, "Return to centre", 130, 83,
                new Py_Timeline_JointServoClip_TlData { Target = 0, Stiffness = 140, Damping = 38, MaxEffort = 85 });
            Add(timeline, "Enabled", "Release the hub", 216, 6,
                new Py_Timeline_JointEnabledClip_TlData { Enabled = false, Hold = true });
            Add(timeline, "Reset", "Reconnect", 236, 12, new Py_Timeline_JointResetClip_TlData());
            EditorUtility.SetDirty(timeline);
            return timeline;
        }

        static TlTrack Add(TimelineAsset timeline, string label, string title, int start, int length, TlClipData data)
        {
            var track = timeline.CreateTrack<TlTrack>(null, label);
            track.Template = data.CreateDefault();
            Clip(track, title, start, length, data);
            return track;
        }

        static void Clip(TlTrack track, string title, int start, int length, TlClipData data)
        {
            var clip = track.CreateClip<TlClip>();
            clip.displayName = title;
            clip.start = start / 60d;
            clip.duration = (start + length) / 60d - clip.start;
            ((TlClip)clip.asset).Data = data;
            EditorUtility.SetDirty(clip.asset);
            EditorUtility.SetDirty(track);
        }

        static PyBodyAsset Profile(string name, Vector3 size, float mass, float friction, float bounce, bool sphere = false)
        {
            var asset = ScriptableObject.CreateInstance<PyBodyAsset>();
            asset.Mode = mass > 0 ? PyBodyMode.Dynamic : PyBodyMode.Static;
            asset.Shape = sphere ? PyShapeKind.Sphere : PyShapeKind.Box;
            asset.BoxSize = size;
            asset.Radius = size.x * 0.5f;
            asset.Friction = friction;
            asset.Restitution = bounce;
            if (mass > 0)
            {
                asset.Mass = mass;
                asset.Response = CollisionResponse.CollideRaiseEvents;
            }
            return Store(asset, name);
        }

        static PyBodyAuthoring Body(Transform parent, string name, PyBodyAsset asset, float x, float y)
        {
            var actor = new GameObject(name);
            actor.transform.SetParent(parent, false);
            actor.transform.localPosition = new Vector3(x, y, 0);
            var body = actor.AddComponent<PyBodyAuthoring>();
            body.Body = asset;
            return body;
        }

        internal static T Store<T>(T value, string name, string extension = ".asset") where T : UnityEngine.Object
        {
            value.name = name;
            AssetDatabase.CreateAsset(value, AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + name + extension));
            return value;
        }
    }
}
