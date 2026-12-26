using System;
using System.Collections.Generic;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    [CustomEditor(typeof(PyTimelinePresets))]
    public sealed class PyTimelinePresetsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var palette = (PyTimelinePresets)target;
            var body = palette.GetComponent<PyBodyAuthoring>();
            EditorGUILayout.HelpBox("Enter the number shown here in a Physics Collider, Shape, Surface or Layers clip. " +
                "Preset 0 always uses the original body. Replacing an asset changes every clip that uses that number.", MessageType.Info);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Preset 0  ·  Original", body ? body.Body : null, typeof(PyBodyAsset), false);
            serializedObject.Update();
            var slots = serializedObject.FindProperty(nameof(PyTimelinePresets.Presets));
            for (int i = 0; i < slots.arraySize; i++)
                EditorGUILayout.PropertyField(slots.GetArrayElementAtIndex(i), new GUIContent("Preset " + (i + 1)));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Preset"))
                {
                    int next = slots.arraySize++;
                    slots.GetArrayElementAtIndex(next).objectReferenceValue = null;
                }
                using (new EditorGUI.DisabledScope(slots.arraySize == 0))
                    if (GUILayout.Button("Remove Last Preset")) slots.arraySize--;
            }
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(PyTimelinePresets.Visuals)), new GUIContent("Shape artwork"), true);
            if (serializedObject.ApplyModifiedProperties())
            {
                palette.RefreshVisuals();
                if (PyTimelinePreview.Current is { } active && palette.transform.IsChildOf(active.Scene.transform))
                    PyTimelinePreview.Refresh(active.Director);
            }
            foreach (string warning in Warnings(palette))
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        public static IEnumerable<string> Warnings(PyTimelinePresets palette)
        {
            if (!palette) yield break;
            var visual = palette.VisualProblem();
            if (visual != null) yield return visual;
            if (!palette.TryGetComponent<PyBodyAuthoring>(out var body) || !body.Body)
                yield return "Assign a py Body asset to define preset 0.";
            var slots = palette.Presets ?? Array.Empty<PyBodyAsset>();
            for (int i = 0; i < slots.Length; i++)
                if (!slots[i]) yield return $"Preset {i + 1} is empty. Assign a py Body asset before baking.";
            var scene = palette.GetComponentInParent<PyTimelineScene>();
            var directors = scene ? scene.GetComponentsInChildren<PlayableDirector>(true) : palette.GetComponents<PlayableDirector>();
            foreach (var director in directors)
                foreach (var issue in CheckTracks(palette, slots, director)) yield return issue;
        }

        static IEnumerable<string> CheckTracks(PyTimelinePresets palette, PyBodyAsset[] slots, PlayableDirector director)
        {
            var pending = new Queue<TimelineAsset>();
            var seen = new HashSet<TimelineAsset>();
            pending.Enqueue(director.playableAsset as TimelineAsset);
            if (director.TryGetComponent<TlAlsoPlays>(out var extra))
            {
                if (extra.Timelines != null)
                    foreach (var timeline in extra.Timelines) pending.Enqueue(timeline);
                if (extra.PlayOnAwake != null)
                    foreach (var timeline in extra.PlayOnAwake) pending.Enqueue(timeline);
            }
            while (pending.Count > 0)
            {
                var timeline = pending.Dequeue();
                if (!timeline || !seen.Add(timeline)) continue;
                var settings = TlDirectorTimelines.Settings(timeline);
                if (settings && settings.End == TlEnd.Next) pending.Enqueue(settings.Next);
                foreach (var marker in TlDirectorTimelines.Markers(timeline))
                    foreach (var next in TlDirectorTimelines.Targets(marker.Data)) pending.Enqueue(next);
                foreach (var track in timeline.GetOutputTracks())
                {
                    if (!(track is TlTrack tl) || track.mutedInHierarchy) continue;
                    bool receives = PyPhysicsBlocks.TargetOf(director, tl) == palette.gameObject;
                    foreach (var clip in track.GetClips())
                    {
                        if (!(clip.asset is TlClip source) || source.Data == null) continue;
                        foreach (var next in TlDirectorTimelines.Targets(source.Data)) pending.Enqueue(next);
                        if (!receives) continue;
                        int id;
                        switch (source.Data)
                        {
                            case Py_Timeline_ColliderClip_TlData collider: id = collider.Preset; break;
                            case Py_Timeline_ShapeClip_TlData shape: id = shape.Preset; break;
                            case Py_Timeline_SurfaceClip_TlData surface: id = surface.Preset; break;
                            case Py_Timeline_LayersClip_TlData layers: id = layers.Preset; break;
                            default: continue;
                        }
                        if (id == 0 || (id > 0 && id <= slots.Length && slots[id - 1])) continue;
                        string location = $"{timeline.name} / {track.name} / {source.Data.MenuName} at {clip.start:0.##} s";
                        if (id < 0)
                            yield return $"{location} uses preset {id}. Choose 0 for the original body or a numbered preset above.";
                        else if (id <= slots.Length)
                            yield return $"{location} uses empty preset {id}. Assign its asset or select preset 0.";
                        else
                            yield return $"{location} uses preset {id} outside the available range 0–{slots.Length}. Change the clip or add the missing preset.";
                    }
                }
            }
        }
    }
}
