using System;
using System.IO;
using Inp.UnityHost;
using Inp.UnityHost.Editor;
using Studio.Authoring;
using Studio.InputLab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioInputLabBuilder
    {
        public const string Folder = "Assets/Input Lab";
        public const string ScenePath = Folder + "/Input Lab.unity";
        public const string Menu = "Studio/Build Input Lab";
        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(Menu, priority = 24)]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!IsBuilt) BuildMissing();
            else if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem(Menu, true)]
        static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        public static void BuildMissing()
        {
            if (IsBuilt) return;
            InputStarter.Create(Folder, out var program, out var profile);
            string settingsPath = Folder + "/Lab Settings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<InputLabSettings>(settingsPath);
            if (settings == null)
            {
                if (File.Exists(settingsPath)) throw new InvalidOperationException("Repair " + settingsPath);
                settings = ScriptableObject.CreateInstance<InputLabSettings>();
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            string guide = Folder + "/README.md";
            if (!File.Exists(guide))
            {
                File.WriteAllText(guide, "# Input Lab\n\nPress J then K to trigger Rising strike. Watch the matching history turn gray. " +
                    "Press C twice and use P to supply the same move to the whole squad.\n\n" +
                    "J three times triggers Flurry. Hold Left Shift and press K for Counter. X clears the buffer. B blocks attacks. " +
                    "The on-screen buttons and gamepad use the same checks.\n\n" +
                    "Edit Controls for bindings, Moves for checks and Lab Settings for squad size and timing. " +
                    "To shorten Rising strike, open its second step and lower Max Gap, then press Play.\n");
                AssetDatabase.ImportAsset(guide);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Input Lab Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = settings.Background;
            camera.cullingMask = 0;
            camera.orthographic = true;
            var root = new GameObject("Input Lab");
            var session = root.AddComponent<InputSession>();
            session.Program = program;
            var seat = root.AddComponent<InputSeat>();
            seat.Session = session;
            seat.Profile = profile;
            var view = root.AddComponent<InputLabView>();
            view.Session = session;
            view.Controls = seat;
            view.Settings = settings;
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Unable to save " + ScenePath);
            Debug.Log("STUDIO_INPUT_LAB Saved " + ScenePath);
        }
    }
}
