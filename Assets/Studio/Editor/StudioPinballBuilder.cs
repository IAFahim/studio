using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioPinballBuilder
    {
        public const string Folder = "Assets/Pinball";
        public const string ScenePath = Folder + "/Pinball.unity";
        public const string SettingsPath = Folder + "/Pinball Settings.asset";
        public const string BuildMenu = "Studio/Build Pinball";
        const string RebuildMenu = "Studio/Rebuild Pinball...";

        const string Readme =
            "# Pinball\n\n" +
            "Hold Space and release to launch. Use the left and right arrows to flip, Up to nudge and M for three balls.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 25)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 26)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Pinball?",
                "This replaces the generated scene and its scene edits. Pinball Settings.asset is kept.\n\n" + ScenePath,
                "Rebuild", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        [MenuItem(RebuildMenu, true)]
        static bool CanRebuild() => CanBuild() && IsBuilt;

        public static void Open(bool play)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (IsBuilt) AssignButtons(AssetDatabase.LoadAssetAtPath<StudioPinballSettings>(SettingsPath));
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                if (IsBuilt) EditorSceneManager.OpenScene(ScenePath);
                else BuildScene();
            }
            if (play) EditorApplication.EnterPlaymode();
        }

        internal static void BuildMissing()
        {
            if (!IsBuilt) BuildScene();
        }

        static void AssignButtons(StudioPinballSettings settings)
        {
            if (settings && !settings.ButtonsAssigned)
            {
                settings.Launch ??= StudioDemoAssets.ActionReference("Pinball", "Launch");
                settings.Left ??= StudioDemoAssets.ActionReference("Pinball", "LeftFlipper");
                settings.Right ??= StudioDemoAssets.ActionReference("Pinball", "RightFlipper");
                settings.Nudge ??= StudioDemoAssets.ActionReference("Pinball", "Nudge");
                settings.Multiball ??= StudioDemoAssets.ActionReference("Pinball", "Multiball");
                settings.ButtonsAssigned = true;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
        }

        static void BuildScene()
        {
            StudioDemoAssets.MakeFolder(Folder, Readme);
            var settings = StudioDemoAssets.LoadOrCreate<StudioPinballSettings>(SettingsPath, "Pinball", fresh =>
            {
                bool newPaint = !File.Exists(Folder + "/Pinball Paint.mat");
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Pinball Paint", Color.white);
                if (!newPaint) return;
                fresh.Paint.shader = Shader.Find("Universal Render Pipeline/Unlit") ?? fresh.Paint.shader;
                EditorUtility.SetDirty(fresh.Paint);
            });
            AssignButtons(settings);
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Pinball").AddComponent<StudioPinball>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
