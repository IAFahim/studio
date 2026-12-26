using System;
using Py.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Tl.Unity;

namespace Py.Timeline
{
    [InitializeOnLoad]
    [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PyTimelinePreview
    {
        static PyPreviewCache current;
        static PlayableDirector failure;
        static string message;
        static int failedRevision;

        static int Revision(PlayableDirector owner)
        {
            int value = EditorUtility.GetDirtyCount(owner);
            if (!(owner.playableAsset is TimelineAsset timeline)) return value;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (!(track is TlTrack tl)) continue;
                var receiver = owner.GetGenericBinding(tl) as GameObject;
                value = HashCode.Combine(value, receiver ? receiver.GetEntityId().GetHashCode() : 0,
                    receiver && receiver.activeInHierarchy, receiver ? receiver.GetComponentCount() : 0,
                    EditorUtility.GetDirtyCount(tl));
                if (receiver && PyPhysicsBlocks.BlockFor(tl) is PyPhysicsBlock block)
                    value = HashCode.Combine(value, PyPhysicsBlocks.Supports(receiver, block));
            }
            return value;
        }
        static bool invalidated;
        static bool scheduled;
        static bool evaluating;

        public static PyPreviewCache Current => current;
        public static string Error => message;
        public static bool IsSeeking => scheduled;

        static PyTimelinePreview()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            TlPreview.ScenePreview += Evaluate;
            TlPreview.PreviewEnded += End;
            Undo.undoRedoPerformed += OnUndo;
            AssemblyReloadEvents.beforeAssemblyReload += Release;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.sceneClosing += OnSceneClosing;
            EditorApplication.quitting += Release;
        }

        static void Invalidate()
        {
            invalidated = true;
            failure = null;
            message = null;
        }

        static void OnUndo()
        {
            if (current == null || !current.Visible) return;
            Invalidate();
            EditorApplication.update -= Reevaluate;
            EditorApplication.update += Reevaluate;
        }

        static void Reevaluate()
        {
            EditorApplication.update -= Reevaluate;
            if (!invalidated || current == null || !current.Visible || !AnimationMode.InAnimationMode() ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            var director = current.Director;
            if (director == null || !director.isActiveAndEnabled)
            {
                Clear();
                return;
            }
            director.Evaluate();
            SceneView.RepaintAll();
        }

        static bool Evaluate(PlayableDirector director, uint tick, bool showOnObject, out TlPreview.Result result)
        {
            result = default;
            if (evaluating || EditorApplication.isPlayingOrWillChangePlaymode) return false;
            var scene = director.GetComponentInParent<PyTimelineScene>();
            if (scene == null || !scene.isActiveAndEnabled || !scene.Preview ||
                !PyTimelineSimulation.HasPhysics(director))
            {
                if (current?.Director == director) Clear();
                return false;
            }
            if (failure == director)
            {
                if (failedRevision == Revision(director)) return true;
                Invalidate();
            }
            evaluating = true;
            bool read = !showOnObject && current != null && current.Visible && AnimationMode.InAnimationMode();
            try
            {
                if (tick > int.MaxValue - 1) throw new ArgumentOutOfRangeException(nameof(tick));
                if (read)
                {
                    result = current.Read(scene, director, (int)tick, invalidated);
                    return true;
                }
                bool same = current != null && current.Director == director && current.Scene == scene && !invalidated;
                if (!same || current.Stale)
                {
                    var previous = current;
                    var resumed = same ? previous.Repack() : null;
                    try
                    {
                        Clear();
                    }
                    catch
                    {
                        resumed?.Dispose();
                        throw;
                    }
                    current = new PyPreviewCache(scene, director, resumed, previous);
                }
                if (showOnObject && scheduled && current.Requested == (int)tick) return true;
                result = current.Seek((int)tick, showOnObject, showOnObject);
                Schedule(showOnObject && current.Pending);
                return true;
            }
            catch (Exception error)
            {
                if (read) Debug.LogWarning("Could not sample py Timeline. " + (error.InnerException ?? error).Message, director);
                else Failed(director, error);
                return true;
            }
            finally
            {
                evaluating = false;
            }
        }

        static void Schedule(bool needed)
        {
            if (needed == scheduled) return;
            scheduled = needed;
            if (needed) EditorApplication.update += Continue;
            else EditorApplication.update -= Continue;
        }

        public static void Continue()
        {
            if (!scheduled || evaluating) return;
            var state = current;
            if (state == null || state.Director == null || !state.Director.isActiveAndEnabled ||
                state.Scene == null || !state.Scene.isActiveAndEnabled || !state.Scene.Preview ||
                !AnimationMode.InAnimationMode() || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Clear();
                return;
            }
            try
            {
                if (invalidated || state.Stale)
                {
                    Evaluate(state.Director, (uint)state.Requested, true, out _);
                    return;
                }
                state.Seek(state.Requested, true, true);
                Schedule(state.Pending);
                SceneView.RepaintAll();
            }
            catch (Exception error)
            {
                Failed(state.Director, error);
            }
        }

        static void Failed(PlayableDirector director, Exception error)
        {
            Clear();
            failure = director;
            failedRevision = Revision(director);
            message = (error.InnerException ?? error).Message;
            Debug.LogWarning("Py Timeline preview stopped. " + message, director);
        }

        public static void Refresh(PlayableDirector director)
        {
            Invalidate();
            if (director != null && AnimationMode.InAnimationMode()) director.Evaluate();
        }

        static void OnSceneClosing(Scene scene, bool removing)
        {
            if (current != null && (current.Scene == null || current.Scene.gameObject.scene == scene)) Clear();
        }

        static void OnPlayMode(PlayModeStateChange _) => Clear();

        static void End(PlayableDirector director)
        {
            if (current?.Director == director || failure == director) Clear();
        }

        public static void Clear()
        {
            EditorApplication.update -= Reevaluate;
            Schedule(false);
            var session = current;
            current = null;
            invalidated = false;
            failure = null;
            message = null;
            session?.Dispose();
        }

        static void Release()
        {
            Clear();
            TlPreview.ScenePreview -= Evaluate;
            TlPreview.PreviewEnded -= End;
            Undo.undoRedoPerformed -= OnUndo;
            AssemblyReloadEvents.beforeAssemblyReload -= Release;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorSceneManager.sceneClosing -= OnSceneClosing;
            EditorApplication.quitting -= Release;
        }
    }
}
