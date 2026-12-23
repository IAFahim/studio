using System;
using System.IO;
using System.Linq;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    public static class StudioPyGrabBuilder
    {
        public const string Folder = "Assets/Py Grab";
        public const string ScenePath = Folder + "/Py Grab.unity";
        public const string SettingsPath = Folder + "/Grab Settings.asset";
        public const string BuildMenu = "Studio/Build Py Grab Demo";
        const string RebuildMenu = "Studio/Rebuild Py Grab Demo...";
        const string ReadmePath = Folder + "/README.md";
        const string ActionsPath = "Assets/InputSystem_Actions.inputactions";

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
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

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
        static bool CanRebuild() => !EditorApplication.isPlayingOrWillChangePlaymode && IsBuilt;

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
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(Folder));
            if (!File.Exists(ReadmePath))
            {
                File.WriteAllText(ReadmePath, Readme);
                AssetDatabase.ImportAsset(ReadmePath);
            }

            var settings = LoadOrCreateSettings();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera view = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<Camera>(out var camera)) view = camera;
            var demo = new GameObject("Py Grab").AddComponent<StudioPyGrab>();
            demo.Settings = settings;
            demo.View = view;
            demo.PlaceCamera();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath + ".");
        }

        static StudioPyGrabSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<StudioPyGrabSettings>(SettingsPath);
            if (settings != null) return settings;
            if (File.Exists(SettingsPath))
                throw new InvalidOperationException(SettingsPath + " is not a Py Grab settings asset. Move it away, then build again.");
            settings = ScriptableObject.CreateInstance<StudioPyGrabSettings>();
            settings.CrateMaterial = LoadOrCreateMaterial("Crate", Color.white);
            settings.FloorMaterial = LoadOrCreateMaterial("Floor", new Color(0.32f, 0.34f, 0.38f));
            var actions = AssetDatabase.LoadAllAssetsAtPath(ActionsPath).OfType<InputActionReference>().ToArray();
            settings.Point = Action(actions, "UI", "Point");
            settings.Press = Action(actions, "UI", "Click");
            settings.PutBack = Action(actions, "Player", "Interact");
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        internal static InputActionReference Action(InputActionReference[] actions, string map, string name)
        {
            var found = actions.FirstOrDefault(reference => reference.action != null
                && reference.action.actionMap != null && reference.action.actionMap.name == map && reference.action.name == name);
            if (found == null)
                throw new InvalidOperationException("Missing " + map + "/" + name + " in " + ActionsPath + ". Restore the action, then build again.");
            return found;
        }

        static Material LoadOrCreateMaterial(string name, Color color)
        {
            var path = Folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var material = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial) { name = name, color = color };
            Object.DestroyImmediate(probe);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
