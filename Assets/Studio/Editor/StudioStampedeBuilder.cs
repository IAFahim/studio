using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioStampedeBuilder
    {
        public const string Folder = "Assets/Stampede";
        public const string ScenePath = Folder + "/Stampede.unity";
        public const string SettingsPath = Folder + "/Park Settings.asset";
        public const string BuildMenu = "Studio/Build Stampede";
        const string RebuildMenu = "Studio/Rebuild Stampede...";

        const string Readme =
            "# Stampede\n\n" +
            "Drag the ice cream truck to lead the Pips. J jumps and L rests the distant runners.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 25)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 26)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Stampede?",
                "This replaces the generated scene and its scene edits. Park Settings.asset is kept.\n\n" + ScenePath,
                "Rebuild", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        [MenuItem(RebuildMenu, true)]
        static bool CanRebuild() => CanBuild() && IsBuilt;

        public static void Open(bool play)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (IsBuilt) ConnectButtons(AssetDatabase.LoadAssetAtPath<StudioStampedeSettings>(SettingsPath));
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

        static void ConnectButtons(StudioStampedeSettings settings)
        {
            if (!settings) return;
            bool changed = Connect(ref settings.Point, "UI", "Point");
            changed |= Connect(ref settings.Press, "UI", "Click");
            changed |= Connect(ref settings.Jump, "Stampede", "Jump");
            changed |= Connect(ref settings.Rest, "Stampede", "Rest");
            if (!changed) return;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        static bool Connect(ref InputActionReference button, string map, string name)
        {
            if (button && button.action != null) return false;
            button = StudioDemoAssets.ActionReference(map, name);
            return true;
        }

        static void BuildScene()
        {
            StudioDemoAssets.MakeFolder(Folder, Readme);
            var settings = StudioDemoAssets.LoadOrCreate<StudioStampedeSettings>(SettingsPath, "Stampede", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Park Paint", Color.white);
                fresh.Paint.enableInstancing = true;
                EditorUtility.SetDirty(fresh.Paint);
            });
            ConnectButtons(settings);
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Stampede").AddComponent<StudioStampede>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
