using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioPyGrabBuilder
    {
        public const string Folder = "Assets/Py Grab";
        public const string ScenePath = Folder + "/Py Grab.unity";
        public const string SettingsPath = Folder + "/Grab Settings.asset";
        public const string BuildMenu = "Studio/Build Py Grab Demo";
        const string RebuildMenu = "Studio/Rebuild Py Grab Demo...";

        const string Readme =
            "# Py Grab\n\n" +
            "Hold the left mouse button on a crate and drag it. py pulls the point you grabbed toward the pointer with a spring and a damper, " +
            "and the pull never exceeds Max Force, so light crates lift and swing while the heavy crate stays on the floor.\n\n" +
            "Every number is in Grab Settings.asset: the crates (name, position, size, mass, colour), the spring, the damping, the force cap, " +
            "the level hold, the controls and the camera. Change a value, then press Play or Put crates back (E). " +
            "The heavy crate weighs about 1,470 N (150 kg): set Max Force and Stiffness to 2,000 and it lifts too.\n\n" +
            "Studio > Rebuild Py Grab Demo... writes the scene again and keeps Grab Settings.asset. This folder is generated and not committed.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 25)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 26)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Py Grab Demo?",
                "This replaces the generated scene and its scene edits. Grab Settings.asset is kept.\n\n" + ScenePath,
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
            var settings = StudioDemoAssets.LoadOrCreate<StudioPyGrabSettings>(SettingsPath, "Py Grab", fresh =>
            {
                fresh.CrateMaterial = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Crate", Color.white);
                fresh.FloorMaterial = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Floor", new Color(0.32f, 0.34f, 0.38f));
                fresh.Point = StudioDemoAssets.ActionReference("UI", "Point");
                fresh.Press = StudioDemoAssets.ActionReference("UI", "Click");
                fresh.PutBack = StudioDemoAssets.ActionReference("Player", "Interact");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Py Grab").AddComponent<StudioPyGrab>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
