using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioTimeLabBuilder
    {
        public const string Folder = "Assets/Time Lab";
        public const string ScenePath = Folder + "/Time Lab.unity";
        public const string SettingsPath = Folder + "/Time Lab Settings.asset";
        public const string BuildMenu = "Studio/Build Time Lab";
        const string RebuildMenu = "Studio/Rebuild Time Lab...";

        const string Readme = "# Time Lab\n\nPoint at the rock and press F. Click five times. Shift + R rewinds the room. Rebuilding keeps your settings.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 154)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 155)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Time Lab?",
                "This replaces the generated scene and its scene edits. Time Lab Settings.asset is kept.\n\n" + ScenePath,
                "Rebuild", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        [MenuItem(RebuildMenu, true)]
        static bool CanRebuild() => CanBuild() && IsBuilt;

        public static void Open(bool play)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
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

        static void BuildScene()
        {
            StudioDemoAssets.MakeFolder(Folder, Readme);
            var settings = StudioDemoAssets.LoadOrCreate<StudioTimeLabSettings>(SettingsPath, "Time Lab", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Clockwork", Color.white);
                fresh.Move = StudioDemoAssets.ActionReference("Player", "Move");
                fresh.Point = StudioDemoAssets.ActionReference("UI", "Point");
                fresh.Press = StudioDemoAssets.ActionReference("UI", "Click");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Time Lab").AddComponent<StudioTimeLab>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
