using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public abstract class PyTimelineSceneFixture
    {
        Scene sandbox;

        protected static T CreateTransient<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            if (asset is TimelineAsset) asset.hideFlags = HideFlags.HideAndDontSave;
            return asset;
        }

        protected static void DestroyTransientObjects(List<UnityEngine.Object> created)
        {
            for (int i = created.Count - 1; i >= 0; i--)
            {
                var item = created[i];
                if (!item || EditorUtility.IsPersistent(item)) continue;
                if (item is IPlayableAsset || item is IMarker) Undo.ClearUndo(item);
                UnityEngine.Object.DestroyImmediate(item);
            }
            created.Clear();
        }

        protected GameObject Spawn(string name)
        {
            var actor = new GameObject(name);
            try
            {
                SceneManager.MoveGameObjectToScene(actor, sandbox);
                if (actor.scene != sandbox)
                    throw new InvalidOperationException($"Could not place '{name}' in the Py Timeline test scene.");
                return actor;
            }
            catch
            {
                if (actor) UnityEngine.Object.DestroyImmediate(actor);
                throw;
            }
        }

        [SetUp]
        public void OpenTestScene()
        {
            Undo.IncrementCurrentGroup();
            sandbox = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void CloseTestScene()
        {
            try
            {
                if (sandbox.IsValid())
                    Assert.IsTrue(EditorSceneManager.ClosePreviewScene(sandbox));
            }
            finally
            {
                Undo.IncrementCurrentGroup();
            }
        }
    }
}
