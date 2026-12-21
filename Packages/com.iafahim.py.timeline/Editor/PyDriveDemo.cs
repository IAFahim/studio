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
    public static class PyDriveDemo
    {
        public const string Folder = "Assets/PyDriveTimeline";
        public const string Stage = Folder + "/Slalom Lab.unity";
        public const string Actors = Folder + "/Training Circuit.unity";
        public const int Ticks = 300;
        public const float Bay = 23.75f;
        public static bool IsBuilt => File.Exists(Stage) && File.Exists(Actors);

        [MenuItem("Studio/Build Py Drive Demo", priority = 26)]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMissing();
            var driver = OpenForEditing();
            if (Application.isBatchMode) return;
            Selection.activeGameObject = driver.gameObject;
            var view = SceneView.lastActiveSceneView;
            if (view && Camera.main)
            {
                view.LookAt(DriveLook.Focus, Camera.main.transform.rotation, 19f, true, true);
                view.sceneLighting = true;
                view.drawGizmos = true;
            }
            TimelineEditor.GetOrCreateWindow().SetTimeline(driver);
        }

        public static PlayableDirector OpenForEditing()
        {
            if (!SceneManager.GetSceneByPath(Stage).isLoaded) EditorSceneManager.OpenScene(Stage);
            var host = SceneManager.GetSceneByPath(Stage).GetRootGameObjects().Select(g => g.GetComponent<SubScene>()).Single(s => s);
            if (!host.IsLoaded) SubSceneUtility.EditScene(host);
            return host.EditingScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayableDirector>())
                .Single(d => d.GetComponent<PyVehicleAuthoring>());
        }

        public static void BuildMissing()
        {
            if (IsBuilt) return;
            if (File.Exists(Stage) || File.Exists(Actors))
                throw new InvalidOperationException("Part of Slalom Lab already exists. Move the demo folder aside before rebuilding the scene pair.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "PyDriveTimeline");
            var look = new DriveLook();
            var course = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Slalom Lab");
            root.AddComponent<PyTimelineScene>().ShowShapes = false;
            var settings = ScriptableObject.CreateInstance<PyWorldAsset>();
            settings.Capacity = 64;
            root.GetComponent<PyWorldAuthoring>().Settings = Store(settings, "Circuit settings");
            var deck = Box("Asphalt", new Vector3(13, 0.5f, 35));
            var barrier = Box("Tyre wall", new Vector3(1, 0.9f, 4));
            var cone = Box("Moveable cone", new Vector3(0.62f, 0.8f, 0.62f), 1.6f);
            GameObject Body(string name, PyBodyAsset profile, float x, float y, float z)
            {
                var piece = new GameObject(name);
                piece.transform.SetParent(root.transform, false);
                piece.transform.localPosition = new Vector3(x, y, z);
                piece.AddComponent<PyBodyAuthoring>().Body = profile;
                return piece;
            }

            look.Road(Body("Practice pad", deck, 2f, -0.25f, 12.5f));
            for (int side = -1; side <= 1; side += 2)
            {
                string edge = side < 0 ? "Left" : "Right";
                for (int row = 0; row < 3; row++)
                    look.Wall(Body($"{edge} tyres {row + 1}", barrier, 2f + side * 5.7f, 0.45f, 1f + 11.5f * row));
                look.Cone(Body("Gate 1  ·  " + edge, cone, 1.45f + side * 2.65f, 0.402f, 4.5f));
                look.Cone(Body("Gate 2  ·  " + edge, cone, 4f + side * 2.25f, 0.402f, 11.3f));
                look.Cone(Body("Gate 3  ·  " + edge, cone, 2.5f + side * 3.05f, 0.402f, 17.1f));
            }

            var kart = new GameObject("Kart 07   ·   Edit my Timeline");
            kart.transform.SetParent(root.transform, false);
            kart.transform.localPosition = Vector3.up * 0.8f;
            var car = ScriptableObject.CreateInstance<PyVehicleAsset>();
            car.LinearDamping = 0.04f;
            car.AngularDamping = 0.02f;
            kart.AddComponent<PyVehicleAuthoring>().Vehicle = Store(car, "Rear drive kart");
            look.Kart(kart, car);
            var director = kart.AddComponent<PlayableDirector>();
            director.playableAsset = Score();
            director.playOnAwake = true;
            director.extrapolationMode = DirectorWrapMode.Hold;
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(course, Actors)) throw new IOException(Actors);

            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            look.Stage();
            var sub = new GameObject("Training Circuit").AddComponent<SubScene>();
            sub.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(Actors);
            sub.AutoLoadScene = true;
            if (!EditorSceneManager.SaveScene(stage, Stage)) throw new IOException(Stage);
            string guide = Folder + "/README.md";
            if (!File.Exists(guide))
            {
                File.WriteAllText(guide, "# Slalom Lab\n\nOpen **Studio > Build Py Drive Demo**. The Timeline opens on Kart 07. Enable Preview, scrub at 60 Hz and keep the four tyres between each pair of cones. Disable Preview to restore the starting grid. Press Play to drive the sequence in ECS.\n\n" +
                    "## Read the run\n\n- **Acceleration** launches the rear wheels at frame 8.\n- **Steering** turns right at 32, left at 88, then right at 170 to line up with the green box.\n- **Handbrake** locks the rear axle for a short slide from 164 to 178.\n- **Brake** slows both axles from 225 to 272. The kart should settle inside the green outline by frame 299.\n\n" +
                    "## Try it\n\nSelect **Park inside the box** and change Pressure from 0.96 to 0.24. Scrub back to 220, then to 299. The nose crosses the end of the box and the kart is still moving. Restore 0.96 and compare. Next try changing Turn on the first Steering clip. The cones are physical bodies, so a missed gate can knock one over.\n\n" +
                    "The **Rear drive kart** asset controls suspension, grip and engine torque. The four wheels cast rays into the asphalt. The chassis, tyre stacks and cones use box colliders. Enable Show Shapes on Slalom Lab to inspect the physics geometry.\n");
                AssetDatabase.ImportAsset(guide);
            }
            AssetDatabase.SaveAssets();
        }

        static TimelineAsset Score()
        {
            var score = TlTimelines.CreateAsset();
            score.durationMode = TimelineAsset.DurationMode.FixedLength;
            score.fixedDuration = Ticks / 60d;
            Store(score, "Thread the gates", ".playable");
            TlTrack Track(string name, TlClipData prototype)
            {
                var track = score.CreateTrack<TlTrack>(null, name);
                track.Template = prototype;
                return track;
            }
            void Span(TlTrack track, string name, int start, int end, TlClipData data)
            {
                var clip = track.CreateClip<TlClip>();
                clip.displayName = name;
                clip.start = start / 60d;
                clip.duration = end / 60d - clip.start;
                ((TlClip)clip.asset).Data = data;
                EditorUtility.SetDirty(clip.asset);
                EditorUtility.SetDirty(track);
            }
            Span(Track("Acceleration", new Py_Timeline_AccelerationClip_TlData()), "Launch", 8, 162,
                new Py_Timeline_AccelerationClip_TlData { Throttle = 1f });
            var steering = Track("Steering", new Py_Timeline_SteeringClip_TlData());
            Span(steering, "Turn right", 32, 88, new Py_Timeline_SteeringClip_TlData { Turn = 0.6f });
            Span(steering, "Cut left", 88, 170, new Py_Timeline_SteeringClip_TlData { Turn = -0.85f });
            Span(steering, "Straighten out", 170, 242, new Py_Timeline_SteeringClip_TlData { Turn = 0.88f });
            Span(Track("Handbrake", new Py_Timeline_HandbrakeClip_TlData()), "Slide", 164, 178,
                new Py_Timeline_HandbrakeClip_TlData { Pressure = 0.68f });
            Span(Track("Brake", new Py_Timeline_BrakeClip_TlData()), "Park inside the box", 225, 272,
                new Py_Timeline_BrakeClip_TlData { Pressure = 0.96f });
            EditorUtility.SetDirty(score);
            return score;
        }

        static PyBodyAsset Box(string name, Vector3 size, float mass = 0f)
        {
            var asset = ScriptableObject.CreateInstance<PyBodyAsset>();
            asset.Shape = PyShapeKind.Box;
            asset.BoxSize = size;
            asset.Mode = mass > 0f ? PyBodyMode.Dynamic : PyBodyMode.Static;
            if (mass > 0f) asset.Mass = mass;
            return Store(asset, name);
        }

        internal static T Store<T>(T value, string name, string suffix = ".asset") where T : UnityEngine.Object
        {
            value.name = name;
            AssetDatabase.CreateAsset(value, AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + name + suffix));
            return value;
        }
    }
}
