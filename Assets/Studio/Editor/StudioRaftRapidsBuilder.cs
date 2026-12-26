using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioRaftRapidsBuilder
    {
        public const string Folder = "Assets/Raft Rapids";
        public const string ScenePath = Folder + "/Raft Rapids.unity";
        public const string SettingsPath = Folder + "/River Settings.asset";
        public const string BuildMenu = "Studio/Build Raft Rapids";
        const string RebuildMenu = "Studio/Rebuild Raft Rapids...";

        const string Readme =
            "# Raft Rapids\n\n" +
            "Press Space to raise or lower the sail. Steer with A and D, click a crate to tow it and press G to mend the raft. Hold W at the beach to drive.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 27)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 28)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Raft Rapids?",
                "This replaces the generated scene and its scene edits. River Settings.asset is kept.\n\n" + ScenePath,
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
            var settings = StudioDemoAssets.LoadOrCreate<StudioRaftRapidsSettings>(SettingsPath, "Raft Rapids", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "River Paint", Color.white);
                fresh.Point = StudioDemoAssets.ActionReference("UI", "Point");
                fresh.Press = StudioDemoAssets.ActionReference("UI", "Click");
                fresh.Move = StudioDemoAssets.ActionReference("Player", "Move");
                fresh.Sail = StudioDemoAssets.ActionReference("Player", "Jump");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Raft Rapids").AddComponent<StudioRaftRapids>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
