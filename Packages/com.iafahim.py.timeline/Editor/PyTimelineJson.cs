using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Py.Unity;
using Py.Vehicles;
using Tl;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public static class PyTimelineJson
    {
        static PlayableDirector Owner(PyTimelineScene scene) =>
            scene.GetComponentsInChildren<PlayableDirector>().FirstOrDefault(d =>
                d.isActiveAndEnabled && d.playOnAwake && (d.GetComponent<PyBodyAuthoring>() || d.GetComponent<PyContactCueAuthoring>() ||
                    d.GetComponent<PyCharacterAuthoring>() || d.GetComponent<PyVehicleAuthoring>()));

        static bool Active(PyTimelineScene scene) =>
            scene && scene.isActiveAndEnabled && scene.gameObject.scene.IsValid();

        public static bool CanExport => Selection.gameObjects.Length == 1 && Selection.activeGameObject &&
            Selection.activeGameObject.TryGetComponent<PyTimelineScene>(out var scene) && Active(scene) && Owner(scene) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !AnimationMode.InAnimationMode();

        public static void Write(string directory)
        {
            if (!CanExport) throw new InvalidOperationException("Stop preview in Edit Mode and select an active Py Timeline Scene with Play On Awake enabled on a physics director.");
            Write(Selection.activeGameObject.GetComponent<PyTimelineScene>(), directory);
        }

        [MenuItem("CONTEXT/PyTimelineScene/Export Physics Timeline JSON...")]
        static void ExportMenu(MenuCommand command)
        {
            var directory = EditorUtility.OpenFolderPanel("Export Physics Timeline JSON to an empty folder", "", "");
            if (string.IsNullOrEmpty(directory)) return;
            try
            {
                Write((PyTimelineScene)command.context, directory);
                Debug.Log("Exported physics timeline JSON to " + directory, command.context);
            }
            catch (Exception error)
            {
                EditorUtility.DisplayDialog("Export Physics Timeline JSON", error.Message, "OK");
            }
        }

        public static void Write(PyTimelineScene scene, string directory)
        {
            if (!Active(scene))
                throw new ArgumentException("Choose an active Py Timeline Scene in an open scene.");
            if (!Path.IsPathFullyQualified(directory) || !Directory.Exists(directory) || Directory.EnumerateFileSystemEntries(directory).Any())
                throw new ArgumentException("Choose an existing empty folder with an absolute path.");
            var director = Owner(scene);
            if (!director) throw new InvalidOperationException("Enable Play On Awake on a child Timeline director.");
            var pair = PyTimelineExport.BakeJson(scene, director);
            var bindings = new HashSet<string>(pair.Actors.Concat(pair.Joints), StringComparer.Ordinal);
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (var child in scene.GetComponentsInChildren<Transform>(true))
            {
                string key = AnimationUtility.CalculateTransformPath(child, scene.transform);
                if (bindings.Contains(key) && (!found.Add(key) || scene.transform.Find(key) != child))
                    throw new InvalidOperationException("Rename ambiguous hierarchy path " + key + ". Avoid duplicate names and slashes.");
            }
            string rig = PyRigJson.Export(pair.Library, pair.Rig, pair.Actors, pair.Joints);
            var stage = Path.Combine(directory, ".py-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            var written = new List<string>();
            try
            {
                var roots = scene.GetComponentsInChildren<PlayableDirector>().Select(d => d.playableAsset as TimelineAsset)
                    .Concat(scene.GetComponentsInChildren<TlAlsoPlays>().SelectMany(a => a.Timelines.Concat(a.PlayOnAwake)))
                    .Concat(scene.GetComponentsInChildren<PyContactCueAuthoring>().SelectMany(c => c.Rules.Select(rule => rule.Timeline)))
                    .Where(asset => asset).Distinct().ToArray();
                var names = TlExport.ExportJson(roots, stage);
                using var world = new TimelineWorld(pair.Library);
                if (names.Count != world.SystemView.TimelineCount || names.Any(name => world.Find(name) == 0))
                    throw new InvalidDataException("Use unique Timeline names matching the baked library.");
                if (names.Any(name => string.Equals(name, "py.rig", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(name, "tl.project", StringComparison.OrdinalIgnoreCase)) ||
                    names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
                    throw new InvalidDataException("Use distinct file names ignoring case. Reserve py.rig and tl.project.");
                File.WriteAllText(Path.Combine(stage, "py.rig.json"), rig);
                foreach (var file in Directory.GetFiles(stage))
                {
                    string path = Path.Combine(directory, Path.GetFileName(file));
                    File.Move(file, path);
                    written.Add(path);
                }
            }
            catch
            {
                foreach (var path in written) File.Delete(path);
                throw;
            }
            finally
            {
                Directory.Delete(stage, true);
            }
        }
    }
}
