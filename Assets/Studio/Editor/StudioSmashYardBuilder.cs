using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioSmashYardBuilder
    {
        public const string Folder = "Assets/Smash Yard";
        public const string ScenePath = Folder + "/Smash Yard.unity";
        public const string SettingsPath = Folder + "/Yard Settings.asset";
        public const string BuildMenu = "Studio/Build Smash Yard";
        const string RebuildMenu = "Studio/Rebuild Smash Yard...";

        const string Readme =
            "# Smash Yard\n\n" +
            "Pick 1 for a boulder, 2 for a grenade or 3 for an arrow. Click to fire. Space blasts the pointer, R repairs the yard and T repeats the shot.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 25)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 26)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Smash Yard?",
                "This replaces the generated scene and its scene edits. Yard Settings.asset is kept.\n\n" + ScenePath,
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
            var settings = StudioDemoAssets.LoadOrCreate<StudioSmashYardSettings>(SettingsPath, "Smash Yard", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Yard Paint", Color.white);
                fresh.Point = StudioDemoAssets.ActionReference("UI", "Point");
                fresh.Press = StudioDemoAssets.ActionReference("UI", "Click");
                fresh.Blast = StudioDemoAssets.ActionReference("Player", "Jump");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Smash Yard").AddComponent<StudioSmashYard>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
