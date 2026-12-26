using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioPySurfacesBuilder
    {
        public const string Folder = "Assets/Py Surfaces";
        public const string ScenePath = Folder + "/Py Surfaces.unity";
        public const string SettingsPath = Folder + "/Surface Settings.asset";
        public const string BuildMenu = "Studio/Build Py Surfaces Demo";
        const string RebuildMenu = "Studio/Rebuild Py Surfaces Demo...";

        const string Readme =
            "# Py Surfaces\n\n" +
            "One py mesh carries three surfaces, one lane each: ice, mud and grass. Every triangle of the mesh names its surface, " +
            "and every crate and car starts at the same speed, so how far each one goes shows how much its surface grips.\n\n" +
            "Rubber on ice is a material pair override. py uses the pair's own friction instead of combining rubber and ice, " +
            "so the rubber crate stops fast on the ice while the wood crate slides on. The cars read a tyre grip per surface.\n\n" +
            "Every number is in Surface Settings.asset: the surfaces (friction, bounce, tyre grip, colour), the lanes, the crate kinds, " +
            "the pair overrides, the cars, the launch speed, the controls and the camera. Change a value, then press Play or Launch again (Space).\n\n" +
            "Studio > Rebuild Py Surfaces Demo... writes the scene again and keeps Surface Settings.asset. This folder is generated and not committed.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 27)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 28)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Py Surfaces Demo?",
                "This replaces the generated scene and its scene edits. Surface Settings.asset is kept.\n\n" + ScenePath,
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
            var settings = StudioDemoAssets.LoadOrCreate<StudioPySurfaceSettings>(SettingsPath, "Py Surfaces", fresh =>
            {
                fresh.SurfaceMaterial = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Surface", Color.white);
                fresh.BodyMaterial = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Body", Color.white);
                fresh.Relaunch = StudioDemoAssets.ActionReference("Player", "Jump");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Py Surfaces").AddComponent<StudioPySurfaces>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
