using System;
using Py.Unity;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEngine.Timeline;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;

namespace Py.Timeline
{
    [CustomEditor(typeof(PyTimelineScene))]
    public sealed class PyTimelineSceneInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var scene = (PyTimelineScene)target;
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            var current = PyTimelinePreview.Current;
            if (EditorGUI.EndChangeCheck() && current != null && current.Scene == scene)
            {
                if (!scene.Preview) TlPreview.Clear();
                else PyTimelinePreview.Refresh(current.Director);
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preview a physics track", EditorStyles.boldLabel);
            if (!scene.GetComponent<PyWorldAuthoring>().Settings)
            {
                EditorGUILayout.HelpBox("Assign a py World Settings asset on this object.", MessageType.Warning);
                return;
            }
            var directors = scene.GetComponentsInChildren<PlayableDirector>();
            if (directors.Length == 0)
            {
                EditorGUILayout.HelpBox("Select a child with a py Body, Character or Vehicle. Choose GameObject > py > Create Physics Timeline.", MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox("Open a Timeline and turn on Preview. Drag a physics object to Target on each track. Scrub to see collisions. Turn off Preview to restore all bodies.", MessageType.Info);
            foreach (var director in directors)
            {
                if (!director.playableAsset) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(director.name, EditorStyles.boldLabel);
                    if (GUILayout.Button("Timeline", GUILayout.Width(75)))
                    {
                        Selection.activeGameObject = director.gameObject;
                        TimelineEditor.GetOrCreateWindow().SetTimeline(director);
                        GUIUtility.ExitGUI();
                    }
                    if (GUILayout.Button("Blocks", GUILayout.Width(65)))
                    {
                        PyPhysicsBlocksWindow.ShowFor(director);
                        GUIUtility.ExitGUI();
                    }
                }
                if (director.playableAsset is TimelineAsset timeline)
                    foreach (var track in timeline.GetOutputTracks())
                        if (track is TlTrack tl) PyPhysicsBlocks.DrawTargetProblem(director, tl);
            }
            if (current != null && current.Scene == scene && current.Displayed >= current.FirstAvailable)
            {
                EditorGUILayout.LabelField("Physics tick", $"{current.Displayed} of {current.Requested}");
                EditorGUILayout.LabelField("Recorded poses", $"{current.FirstAvailable} – {current.LastSimulated}");
                EditorGUILayout.LabelField("History in use", EditorUtility.FormatBytes(current.AllocatedBytes));
                var stats = current.Stats(current.Displayed);
                if (stats.Signals != 0) EditorGUILayout.LabelField("Contact signals", PyTimelineSceneView.SignalSummary(stats));
                if (GUILayout.Button("Recalculate from the scene"))
                    PyTimelinePreview.Refresh(current.Director);
            }
            if (PyTimelinePreview.Error != null)
            {
                EditorGUILayout.HelpBox(PyTimelinePreview.Error, MessageType.Warning);
                if (GUILayout.Button("Retry preview")) PyTimelinePreview.Refresh(TimelineEditor.inspectedDirector);
            }
        }
    }

    public static class PyPreviewFrustum
    {
        public static bool Intersects(in PyPreviewShape shape, Vector3 center, UnityEngine.Plane[] planes)
        {
            var size = shape.Size;
            float radiusSquared = size.x * size.x + size.y * size.y + size.z * size.z;
            if (shape.Kind == PyShapeKind.Capsule) radiusSquared += 2f * size.x * size.y;
            float bound = radiusSquared * 1.0001f + 0.0001f;
            foreach (var plane in planes)
            {
                float distance = plane.GetDistanceToPoint(center);
                if (distance < 0f && distance * distance > bound) return false;
            }
            return true;
        }
    }

    [InitializeOnLoad]
    [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PyTimelineSceneView
    {
        static readonly Color Solid = new Color(0.2f, 0.92f, 1f, 0.92f);
        static readonly Color Trigger = new Color(1f, 0.67f, 0.13f, 0.98f);
        static readonly Color Ghost = new Color(0.8f, 0.68f, 1f, 0.6f);
        static readonly Vector3[] Path = new Vector3[121];
        static readonly UnityEngine.Plane[] Planes = new UnityEngine.Plane[6];
        static GUIStyle title;
        static GUIStyle body;
        static GUIStyle hint;

        static PyTimelineSceneView()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            SceneView.duringSceneGui += Draw;
            AssemblyReloadEvents.beforeAssemblyReload += Release;
        }

        static void Release()
        {
            SceneView.duringSceneGui -= Draw;
            AssemblyReloadEvents.beforeAssemblyReload -= Release;
        }

        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.InSelectionHierarchy | GizmoType.NotInSelectionHierarchy)]
        static void Colliders(PyTimelineScene scene, GizmoType type)
        {
            var cache = PyTimelinePreview.Current;
            if (!scene.ShowShapes || cache == null || cache.Scene != scene || cache.Displayed < cache.FirstAvailable ||
                !AnimationMode.InAnimationMode()) return;
            var camera = Camera.current;
            bool cull = camera && !camera.stereoEnabled;
            if (cull) GeometryUtility.CalculateFrustumPlanes(camera, Planes);
            var previous = Gizmos.color;
            var matrix = Gizmos.matrix;
            try
            {
                for (int i = 0; i < cache.Actors.Length; i++)
                {
                    if (!cache.Actors[i].Transform) continue;
                    var frame = cache.Frame(cache.Displayed, i);
                    if (!cache.TryShape(frame, out var shape)) continue;
                    shape.WorldPose(frame, out var center, out var rotation);
                    if (cull && !PyPreviewFrustum.Intersects(shape, center, Planes)) continue;
                    Gizmos.color = Colour(frame.Response);
                    PyGizmos.Body(new PyBodyDefinition { Shape = shape.Kind, Size = shape.Size }, center, rotation);
                }
            }
            finally
            {
                Gizmos.color = previous;
                Gizmos.matrix = matrix;
            }
        }

        static Color Colour(CollisionResponse response) => response == CollisionResponse.RaiseTriggerEvents ? Trigger :
            response == CollisionResponse.None ? Ghost : Solid;

        internal static string SignalSummary(in PyPreviewStats stats) => stats.Signals == 1 ?
            $"Signal {stats.FirstSignalId}" : $"Signal {stats.FirstSignalId} and {stats.Signals - 1} more";

        static void Draw(SceneView view)
        {
            var cache = PyTimelinePreview.Current;
            if (cache == null || !cache.Scene || !cache.Director || cache.Displayed < cache.FirstAvailable ||
                Event.current.type != EventType.Repaint || !AnimationMode.InAnimationMode()) return;
            var index = cache.DirectorIndex;
            var frame = cache.Frame(cache.Displayed, index);
            var colour = Colour(frame.Response);
            if (cache.Scene.ShowTrajectory)
            {
                int count = Math.Min(Path.Length, cache.Displayed - cache.FirstAvailable + 1);
                for (int i = 0; i < count; i++) Path[i] = cache.Frame(cache.Displayed - count + i + 1, index).Position;
                using (new Handles.DrawingScope(colour))
                {
                    if (count > 1) Handles.DrawAAPolyLine(3f, count, Path);
                    for (int i = count - 1; i >= 0; i -= 15)
                        Handles.DotHandleCap(0, Path[i], Quaternion.identity, HandleUtility.GetHandleSize(Path[i]) * 0.055f, EventType.Repaint);
                }
            }
            if (!cache.Scene.ShowReadout || view.position.width < 340f || view.position.height < 220f) return;
            Handles.BeginGUI();
            try
            {
                title ??= Style(13, FontStyle.Bold, Color.white);
                body ??= Style(12, FontStyle.Normal, Color.white);
                hint ??= Style(11, FontStyle.Normal, new Color(0.71f, 0.8f, 0.85f));
                var stats = cache.Stats(cache.Displayed);
                var state = frame.InvalidPreset ? "Missing preset" : frame.Response == CollisionResponse.RaiseTriggerEvents ? "Trigger" :
                    frame.Response == CollisionResponse.None ? "Pass through" : "Solid";
                string time = cache.Pending ? $"Seeking   {cache.Displayed} / {cache.Requested}" :
                    $"Tick {cache.Displayed}     {cache.Displayed / (double)TlProjectSettings.instance.TicksPerSecond:F2} s";
                var area = new Rect(14f, view.position.height - 142f, 292f, 88f);
                EditorGUI.DrawRect(area, new Color(0.042f, 0.068f, 0.105f, 0.94f));
                EditorGUI.DrawRect(new Rect(area.x, area.y, 3f, area.height), colour);
                GUI.Label(new Rect(area.x + 14, area.y + 7, 265, 19), "PY     " + time, title);
                GUI.Label(new Rect(area.x + 14, area.y + 28, 265, 18), $"{state}   ·   Preset {frame.Preset}   ·   {frame.Velocity.magnitude:F2} m/s", body);
                GUI.Label(new Rect(area.x + 14, area.y + 48, 265, 16), $"{stats.Bodies} bodies     {stats.Contacts} contacts     {stats.Triggers} triggers", hint);
                if (stats.Signals != 0)
                    GUI.Label(new Rect(area.x + 14, area.y + 65, 265, 18), SignalSummary(stats), body);
                else GUI.Label(new Rect(area.x + 14, area.y + 65, 265, 16), "Drag the playhead  ·  Preview off restores poses", hint);
            }
            finally
            {
                Handles.EndGUI();
            }
        }

        static GUIStyle Style(int size, FontStyle weight, Color color) => new GUIStyle(EditorStyles.label)
        {
            fontSize = size, fontStyle = weight, clipping = TextClipping.Clip, normal = { textColor = color }
        };
    }
}
