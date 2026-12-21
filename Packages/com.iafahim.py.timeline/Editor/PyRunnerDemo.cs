using System;
using System.IO;
using System.Linq;
using Py.Character;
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
    public static class PyRunnerDemo
    {
        public const string Folder = "Assets/PyRunnerTimeline";
        public const string Stage = Folder + "/Switchback.unity";
        public const string Actors = Folder + "/Summit Crossing.unity";
        public const int Ticks = 300;
        public const int Takeoff = 44;
        public const int Early = 22;
        public static bool IsBuilt => File.Exists(Stage) && File.Exists(Actors);

        [MenuItem("Studio/Build Py Runner Demo", priority = 27)]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMissing();
            var runner = OpenForEditing();
            if (Application.isBatchMode) return;
            Selection.activeGameObject = runner.gameObject;
            var view = SceneView.lastActiveSceneView;
            if (view && Camera.main)
            {
                view.LookAt(RunnerLook.Focus, Camera.main.transform.rotation, 4.3f, true, true);
                view.sceneLighting = true;
                view.drawGizmos = true;
            }
            TimelineEditor.GetOrCreateWindow().SetTimeline(runner);
        }

        public static PlayableDirector OpenForEditing()
        {
            if (!SceneManager.GetSceneByPath(Stage).isLoaded) EditorSceneManager.OpenScene(Stage);
            var host = SceneManager.GetSceneByPath(Stage).GetRootGameObjects().Select(g => g.GetComponent<SubScene>()).Single(s => s);
            if (!host.IsLoaded) SubSceneUtility.EditScene(host);
            return host.EditingScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayableDirector>())
                .Single(d => d.GetComponent<PyCharacterAuthoring>());
        }

        public static void BuildMissing()
        {
            if (IsBuilt) return;
            if (File.Exists(Stage) || File.Exists(Actors))
                throw new InvalidOperationException("One Switchback scene already exists. Move the demo folder aside before rebuilding the pair.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "PyRunnerTimeline");
            var look = new RunnerLook();
            var course = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Switchback");
            root.AddComponent<PyTimelineScene>().ShowShapes = false;
            var settings = ScriptableObject.CreateInstance<PyWorldAsset>();
            settings.Capacity = 64;
            root.GetComponent<PyWorldAuthoring>().Settings = Store(settings, "Pass settings");

            GameObject Actor(string name, float x, float y)
            {
                var child = new GameObject(name);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = new Vector3(x, y, 0);
                return child;
            }
            GameObject Deck(string name, float x, float y, float width, float height, bool driven = false)
            {
                var body = Actor(name, x, y);
                var box = ScriptableObject.CreateInstance<PyBodyAsset>();
                box.Shape = PyShapeKind.Box;
                box.BoxSize = new Vector3(width, height, 1.7f);
                box.Mode = driven ? PyBodyMode.Kinematic : PyBodyMode.Static;
                body.AddComponent<PyBodyAuthoring>().Body = Store(box, name);
                return body;
            }

            look.Station(Deck("Launch", -5.3f, -0.25f, 3.2f, 0.5f), 3.2f, false);
            var ferry = Deck("Ferry", -1.15f, 0.15f, 2.2f, 0.5f, true);
            look.Ferry(ferry);
            Motion(ferry, "Carry the rider", 91, 45, new Float3(1.65f, 0.8f, 0));
            look.Station(Deck("Summit", 5.25f, 0.95f, 3.5f, 0.5f), 3.5f, true);
            var gate = Deck("Shutter", 4.95f, 4.09f, 1.15f, 0.7f, true);
            look.Shutter(gate);
            Motion(gate, "Lower the shutter", 92, 37, new Float3(0, -1.4f, 0));
            look.Rescue(Deck("Rescue pad", -2.1f, -2.25f, 3.8f, 0.32f));

            var runner = Actor("Pip   ·   Edit my Timeline", -5.96f, 0.01f);
            runner.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var character = runner.AddComponent<PyCharacterAuthoring>();
            var capsule = ScriptableObject.CreateInstance<PyCharacterAsset>();
            capsule.Height = 1.55f;
            capsule.Radius = 0.355f;
            capsule.GroundMaxSpeed = capsule.AirMaxSpeed = 3.8f;
            capsule.GroundSharpness = 28f;
            capsule.JumpSpeed = 7.4f;
            capsule.Gravity = new Vector3(0, -23f, 0);
            capsule.AirAcceleration = 22f;
            capsule.AirDrag = 0f;
            capsule.StepHandling = false;
            character.Character = Store(capsule, "Pip movement");
            var profile = ScriptableObject.CreateInstance<PyPlatformerAsset>();
            profile.Abilities = PlatformerAbilities.Dash | PlatformerAbilities.Crouch;
            profile.DashSpeed = 7.2f;
            profile.DashDuration = 0.115f;
            profile.AirDashes = 1;
            profile.CrouchHeight = 1.025f;
            profile.CrouchMaxSpeed = 2.45f;
            character.Platformer = Store(profile, "Pip abilities");
            look.Courier(runner);
            var run = Score(runner, "Catch the ferry");
            var stride = Track(run, "Movement", "Run to the ferry", 10, 73, new Py_Timeline_MovementClip_TlData { Right = 1 });
            Span(stride, "Cross to the summit", 140, 101, new Py_Timeline_MovementClip_TlData { Right = 1 });
            var jump = Track(run, "Jump", "Board at 44", Takeoff, 12, new Py_Timeline_JumpClip_TlData());
            Span(jump, "Leave the ferry", 142, 11, new Py_Timeline_JumpClip_TlData());
            Track(run, "Dash", "Clear the gap", 155, 12, new Py_Timeline_DashClip_TlData());
            Track(run, "Crouch", "Duck under the shutter", 184, 53, new Py_Timeline_CrouchClip_TlData());
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(course, Actors)) throw new IOException(Actors);

            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            look.Stage();
            var sub = new GameObject("Summit Crossing").AddComponent<SubScene>();
            sub.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(Actors);
            sub.AutoLoadScene = true;
            if (!EditorSceneManager.SaveScene(stage, Stage)) throw new IOException(Stage);
            string guide = Folder + "/README.md";
            if (!File.Exists(guide))
            {
                File.WriteAllText(guide, "# Switchback\n\nOpen **Studio > Build Py Runner Demo**. Turn on Timeline Preview and scrub **Catch the ferry** at 60 Hz. Turn off Preview to return Pip to the launch. Press Play to run the crossing in ECS.\n\n" +
                    "## Fix the missed jump\n\nDrag **Board at 44** left until its start is on frame **22**. At frame **85** Pip is on the lower rescue pad. Drag the same clip back to **44** and scrub to **85** again. Pip should now be riding the turquoise ferry. The yellow stripe marks the takeoff point. Jump fires once at the clip start. Stretching the clip does not increase airtime.\n\n" +
                    "## Tune the crossing\n\n- The first Movement clip ends at 83. From 91 to 135 the ferry carries Pip uphill. Select **Ferry** to adjust the offset in its own Move clip.\n" +
                    "- Jump again at 142 and Dash at 155. Mute Dash to see Pip fall short of the summit. Restore it before testing the shutter.\n" +
                    "- Select **Shutter** to edit its descent. The opening is 1.14 metres high. Crouch starts at 184 and shortens the collision capsule from 1.55 to 1.025 metres. Pip's rigid shell stays the same size. Mute Crouch to see the gate stop Pip. Restore it to reach the checkered flag.\n" +
                    "- Use **Pip movement** to tune the capsule, gravity and jump. Use **Pip abilities** to change dash speed and crouch height. Scenery and the guide rails are visual. Five Py boxes form the course.\n");
                AssetDatabase.ImportAsset(guide);
            }
            AssetDatabase.SaveAssets();
        }

        static TimelineAsset Score(GameObject actor, string title)
        {
            var timeline = TlTimelines.CreateAsset();
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = Ticks / 60d;
            var director = actor.AddComponent<PlayableDirector>();
            director.playOnAwake = true;
            director.extrapolationMode = DirectorWrapMode.Hold;
            director.playableAsset = Store(timeline, title, ".playable");
            return timeline;
        }

        static void Motion(GameObject actor, string name, int start, int length, Float3 offset)
        {
            Track(Score(actor, name), "Move", name, start, length, new Py_Timeline_PlatformMoveClip_TlData { ToOffset = offset, Hold = true });
        }

        static TlTrack Track(TimelineAsset timeline, string name, string title, int start, int length, TlClipData data)
        {
            var track = timeline.CreateTrack<TlTrack>(null, name);
            track.Template = data.CreateDefault();
            Span(track, title, start, length, data);
            EditorUtility.SetDirty(timeline);
            return track;
        }

        static void Span(TlTrack track, string title, int start, int length, TlClipData data)
        {
            var clip = track.CreateClip<TlClip>();
            clip.displayName = title;
            clip.start = start / 60d;
            clip.duration = (start + length) / 60d - clip.start;
            ((TlClip)clip.asset).Data = data;
            EditorUtility.SetDirty(clip.asset);
            EditorUtility.SetDirty(track);
        }

        internal static T Store<T>(T value, string name, string extension = ".asset") where T : UnityEngine.Object
        {
            value.name = name;
            AssetDatabase.CreateAsset(value, AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + name + extension));
            return value;
        }
    }
}
