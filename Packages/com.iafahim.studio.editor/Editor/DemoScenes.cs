using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Authoring
{
    public static class DemoScenes
    {
        const string Key = "Studio.Authoring.DemoScenes";

        [Serializable]
        sealed class Entry
        {
            public string path;
            public string guid;
            public bool loaded;
            public bool active;

            public SceneSetup Setup() => new SceneSetup { path = path, isLoaded = loaded, isActive = active };
        }

        [Serializable]
        sealed class Visit
        {
            public Entry[] home;
            public Entry[] demo;
        }

        public static bool HasDemo => !string.IsNullOrEmpty(SessionState.GetString(Key, ""));

        public static void Open(string path, Action prepare = null, Action buildMissing = null)
        {
            var before = SavedScenes();
            var visit = CheckVisit(before);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose a scene on a demo card.");
            if (buildMissing == null && !Exists(path)) throw Missing(path);

            try
            {
                if (buildMissing != null)
                {
                    buildMissing();
                    if (!Exists(path)) throw Missing(path);
                    SavedScenes();
                }
                if (SceneManager.GetActiveScene().path != path || (visit == null && before.Length > 1))
                {
                    var opened = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    if (!opened.IsValid()) throw new OperationCanceledException();
                }
                if (SceneManager.GetActiveScene().path != path)
                    throw new InvalidOperationException("Could not open " + path + ". Check the Console and try again.");

                prepare?.Invoke();
                Remember(visit?.home ?? before, Capture());
            }
            catch (Exception failure)
            {
                if (!Same(before, Capture()))
                {
                    try
                    {
                        SavedScenes();
                        Restore(before);
                    }
                    catch (Exception restore)
                    {
                        Remember(visit?.home ?? before, Capture());
                        throw new InvalidOperationException(failure.Message + " Studio kept the open scenes and the return point. " +
                            "Save your work before unloading. " + restore.Message, failure);
                    }
                }
                throw;
            }
        }

        public static void Unload()
        {
            if (!HasDemo) return;
            var visit = CheckVisit(SavedScenes());
            Restore(visit.home);
            SessionState.EraseString(Key);
        }

        static void Restore(Entry[] scenes)
        {
            Validate(scenes);
            EditorSceneManager.RestoreSceneManagerSetup(scenes.Select(scene => scene.Setup()).ToArray());
            if (!Same(scenes, Capture()))
                throw new InvalidOperationException("Unity could not restore every scene. Check the Hierarchy and the Console.");
        }

        public static bool KeepCurrent(Func<bool> confirm)
        {
            if (!HasDemo || !confirm()) return false;
            SessionState.EraseString(Key);
            return true;
        }

        static Entry[] SavedScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Stop Play mode and wait for Unity to finish compiling and importing.");
            if (StageUtility.GetCurrentStageHandle() != StageUtility.GetMainStageHandle())
                throw new InvalidOperationException("Return to the main stage before changing demos.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty || string.IsNullOrEmpty(scene.path))
                    throw new InvalidOperationException("Save all scenes, including untitled scenes, before changing demos.");
            }
            var current = Capture();
            Validate(current);
            return current;
        }

        static Visit CheckVisit(Entry[] current)
        {
            if (!HasDemo) return null;
            var visit = JsonUtility.FromJson<Visit>(SessionState.GetString(Key, ""));
            if (visit == null || !Same(visit.demo, current))
                throw new InvalidOperationException("The open scenes changed. Reopen the demo with its original scene setup or choose Keep scenes... to forget the return point.");
            Validate(visit.home);
            return visit;
        }

        static Entry[] Capture() => EditorSceneManager.GetSceneManagerSetup().Select(scene => new Entry
        {
            path = scene.path,
            guid = AssetDatabase.AssetPathToGUID(scene.path, AssetPathToGUIDOptions.OnlyExistingAssets),
            loaded = scene.isLoaded,
            active = scene.isActive
        }).ToArray();

        static bool Same(Entry[] expected, Entry[] current)
        {
            if (expected == null || expected.Length != current.Length) return false;
            for (int i = 0; i < expected.Length; i++)
            {
                var a = expected[i];
                var b = current[i];
                if (a == null || a.path != b.path || a.guid != b.guid || a.loaded != b.loaded || a.active != b.active)
                    return false;
            }
            return true;
        }

        static void Validate(Entry[] scenes)
        {
            if (scenes == null || scenes.Any(scene => scene == null || string.IsNullOrEmpty(scene.path)) ||
                scenes.Count(scene => scene.active) != 1 || scenes.Any(scene => scene.active && !scene.loaded))
                throw new InvalidOperationException("Save your scenes and choose one loaded scene as active.");
            foreach (var scene in scenes)
                if (!Exists(scene.path) || string.IsNullOrEmpty(scene.guid) ||
                    AssetDatabase.AssetPathToGUID(scene.path, AssetPathToGUIDOptions.OnlyExistingAssets) != scene.guid)
                    throw Missing(scene.path);
        }

        static bool Exists(string path) => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;

        static InvalidOperationException Missing(string path) =>
            new InvalidOperationException("Cannot find the original scene at " + path + ". Restore the asset and its metadata, or keep the current scenes.");

        static void Remember(Entry[] home, Entry[] demo) =>
            SessionState.SetString(Key, JsonUtility.ToJson(new Visit { home = home, demo = demo }));
    }
}
