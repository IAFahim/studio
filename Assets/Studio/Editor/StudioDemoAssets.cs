using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    static class StudioDemoAssets
    {
        public const string ActionsPath = "Assets/InputSystem_Actions.inputactions";

        public static void MakeFolder(string folder, string readme)
        {
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
            var path = folder + "/README.md";
            if (File.Exists(path)) return;
            File.WriteAllText(path, readme);
            AssetDatabase.ImportAsset(path);
        }

        public static T LoadOrCreate<T>(string path, string title, Action<T> fill) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            if (File.Exists(path))
                throw new InvalidOperationException(path + " is not a " + title + " settings asset. Move it away, then build again.");
            asset = ScriptableObject.CreateInstance<T>();
            fill(asset);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        public static InputActionReference ActionReference(string map, string name)
        {
            var found = AssetDatabase.LoadAllAssetsAtPath(ActionsPath).OfType<InputActionReference>().FirstOrDefault(reference =>
                reference.action != null && reference.action.actionMap != null && reference.action.actionMap.name == map && reference.action.name == name);
            if (found == null)
                throw new InvalidOperationException("Missing " + map + "/" + name + " in " + ActionsPath + ". Restore the action, then build again.");
            return found;
        }

        public static Material LoadOrCreateMaterial(string folder, string name, Color color)
        {
            var path = folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var material = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial) { name = name, color = color };
            Object.DestroyImmediate(probe);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static Camera NewScene(out Scene scene)
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera view = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<Camera>(out var camera)) view = camera;
            return view;
        }

        public static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("Could not save " + path + ".");
        }
    }
}
