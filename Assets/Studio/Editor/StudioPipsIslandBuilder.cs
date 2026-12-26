using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    [CustomEditor(typeof(StudioPipsIslandSettings))]
    sealed class IslandSettingsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var settings = (StudioPipsIslandSettings)target;
            if (settings.Course.Problem() is string error) EditorGUILayout.HelpBox(error, MessageType.Error);
        }
    }

    public static class StudioPipsIslandBuilder
    {
        public const string Folder = "Assets/Pip's Island";
        public const string ScenePath = Folder + "/Pip's Island.unity";
        public const string SettingsPath = Folder + "/Island Settings.asset";
        public const string BuildMenu = "Studio/Build Pip's Island";
        const string RebuildMenu = "Studio/Rebuild Pip's Island...";

        const string Readme =
            "# Pip's Island\n\n" +
            "Hold D to climb. Hold Space from the summit to glide. Drop into the lagoon, jump at the rocks, jump again and press E to swing. Jump off the rope and off the striped wall, then keep moving right to reach the moon. R returns to the flag. Press 2 for a tour.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 27)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 28)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Pip's Island?",
                "This replaces the generated scene and its scene edits. Island Settings.asset is kept.\n\n" + ScenePath,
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
            var settings = StudioDemoAssets.LoadOrCreate<StudioPipsIslandSettings>(SettingsPath, "Pip's Island", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Lagoon Paint", Color.white);
                fresh.Move = StudioDemoAssets.ActionReference("Player", "Move");
                fresh.Jump = StudioDemoAssets.ActionReference("Player", "Jump");
                fresh.Rope = StudioDemoAssets.ActionReference("Player", "Interact");
                fresh.Restart = StudioDemoAssets.ActionReference("Player", "Previous");
                fresh.Tour = StudioDemoAssets.ActionReference("Player", "Next");
            });
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Pip's Island").AddComponent<StudioPipsIsland>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
