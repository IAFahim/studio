using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioStuntDummiesBuilder
    {
        public const string Folder = "Assets/Stunt Dummies";
        public const string ScenePath = Folder + "/Stunt Dummies.unity";
        public const string SettingsPath = Folder + "/Stunt Settings.asset";
        public const string BuildMenu = "Studio/Build Stunt Dummies";
        const string RebuildMenu = "Studio/Rebuild Stunt Dummies...";

        const string Readme = "# Stunt Dummies\n\nDrag and release to fire. Edit Stunt Settings to change the launch, net and obstacles. Rebuilding keeps your settings.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 54)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 55)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Stunt Dummies?",
                "This replaces the generated scene and its scene edits. Stunt Settings.asset is kept.\n\n" + ScenePath,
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
            var settings = StudioDemoAssets.LoadOrCreate<StudioStuntDummiesSettings>(SettingsPath, "Stunt Dummies", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Enamel", Color.white);
                fresh.Point = StudioDemoAssets.ActionReference("UI", "Point");
                fresh.Press = StudioDemoAssets.ActionReference("UI", "Click");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Stunt Dummies").AddComponent<StudioStuntDummies>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
