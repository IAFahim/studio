using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace Studio.Editor
{
    [CustomEditor(typeof(StudioLaggyRaceSettings))]
    sealed class RaceSettingsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var settings = (StudioLaggyRaceSettings)target;
            if (settings.Course == null || !settings.Course.Valid || !(settings.GraphHeight > 0))
                EditorGUILayout.HelpBox("Use a positive graph height, steering lock of 0.1 to 1, a radius of 25 to 70 m, road width of 10 to 22 m, mud width of 0.5 to 4 m, lane reach up to the road width, grip above 0 up to 1, speeds of 8 to 20 m/s, look ahead of 5 to 12 m, gain of 1 to 3, jitter of 0 to 4 ticks and a positive seed.", MessageType.Error);
        }
    }

    public static class StudioLaggyRaceBuilder
    {
        public const string Folder = "Assets/Laggy Race";
        public const string ScenePath = Folder + "/Laggy Race.unity";
        public const string SettingsPath = Folder + "/Race Settings.asset";
        public const string BuildMenu = "Studio/Build Laggy Race";
        const string RebuildMenu = "Studio/Rebuild Laggy Race...";

        const string Readme =
            "# Laggy Race\n\n" +
            "Hold Up to drive. Tap Right through the bends and Left to widen your turn, Down brakes. Drag Delay and Loss and press P to compare prediction. R restarts.\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 27)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 28)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Laggy Race?",
                "This replaces the generated scene and its scene edits. Race Settings.asset is kept.\n\n" + ScenePath,
                "Rebuild", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        [MenuItem(RebuildMenu, true)]
        static bool CanRebuild() => CanBuild() && IsBuilt;

        public static void Open(bool play)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (IsBuilt) RepairControls();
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
            else RepairControls();
        }

        static void RepairControls()
        {
            var settings = AssetDatabase.LoadAssetAtPath<StudioLaggyRaceSettings>(SettingsPath);
            if (settings) Connect(settings);
        }

        static bool Wire(ref InputActionReference reference, string map, string action)
        {
            var current = reference ? reference.action : null;
            bool legacy = map == "LaggyRace" && current?.actionMap?.name == "Player" && current.name == "Move";
            if (current != null && !legacy) return false;
            reference = StudioDemoAssets.ActionReference(map, action);
            return true;
        }

        static void Connect(StudioLaggyRaceSettings settings)
        {
            bool changed = Wire(ref settings.Move, "LaggyRace", "Move");
            changed |= Wire(ref settings.Prediction, "LaggyRace", "LaggyPrediction");
            changed |= Wire(ref settings.Restart, "LaggyRace", "LaggyRestart");
            changed |= Wire(ref settings.Delay, "LaggyRace", "LaggyDelay");
            changed |= Wire(ref settings.Point, "UI", "Point");
            changed |= Wire(ref settings.Click, "UI", "Click");
            if (!changed) return;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        static void BuildScene()
        {
            StudioDemoAssets.MakeFolder(Folder, Readme);
            var settings = StudioDemoAssets.LoadOrCreate<StudioLaggyRaceSettings>(SettingsPath, "Laggy Race", fresh =>
            {
                fresh.Paint = StudioDemoAssets.LoadOrCreateMaterial(Folder, "Circuit Paint", Color.white);
            });
            Connect(settings);
            var view = StudioDemoAssets.NewScene(out var scene);
            var demo = new GameObject("Laggy Race").AddComponent<StudioLaggyRace>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            StudioDemoAssets.Save(scene, ScenePath);
        }
    }
}
