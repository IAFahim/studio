using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioParcelFactoryBuilder
    {
        public const string Folder = "Assets/Parcel Factory";
        public const string ScenePath = Folder + "/Parcel Factory.unity";
        public const string SettingsPath = Folder + "/Factory Settings.asset";
        public const string BuildMenu = "Studio/Build Parcel Factory";
        const string RebuildMenu = "Studio/Rebuild Parcel Factory...";

        const string Readme =
            "# Parcel Factory\n\n" +
            "A scanner reads each parcel on the moving belt. A flap sends red boxes down the slide and a lift carries blue boxes to the truck.\n\n" +
            "Click the hopper to feed another box, drag the speed slider, drag a box to rescue it or press E to swap routes.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 25)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 26)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Parcel Factory?",
                "This replaces the generated scene and its scene edits. Factory Settings.asset is kept.\n\n" + ScenePath,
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
            var settings = StudioDemoAssets.LoadOrCreate<StudioParcelFactorySettings>(SettingsPath, "Parcel Factory", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Factory Paint", Color.white);
                fresh.Point = StudioDemoAssets.ActionReference("UI", "Point");
                fresh.Click = StudioDemoAssets.ActionReference("UI", "Click");
                fresh.Exchange = StudioDemoAssets.ActionReference("Player", "Interact");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Parcel Factory").AddComponent<StudioParcelFactory>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
