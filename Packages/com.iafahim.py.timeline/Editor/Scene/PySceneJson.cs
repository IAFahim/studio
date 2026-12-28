using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using static Py.Timeline.PhysicsRecording;

namespace Py.Timeline
{
    [CustomEditor(typeof(PySceneVehicle))]
    internal sealed class SceneVehicleInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var vehicle = (PySceneVehicle)target;
            var body = vehicle.GetComponent<PySceneBody>();
            using (new EditorGUI.DisabledScope(body == null || body.Scene != null))
            {
                if (GUILayout.Button("Apply Py car preset to vehicle and body")) vehicle.ApplyCarPreset();
                DrawDefaultInspector();
            }
            if (body == null || !body.isActiveAndEnabled || !vehicle.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox("Enable both Scene Body and Scene Vehicle before binding the four driving tracks.", MessageType.Warning);
                return;
            }
            try
            {
                body.Describe();
            }
            catch (ArgumentException problem)
            {
                EditorGUILayout.HelpBox(problem.Message, MessageType.Error);
                return;
            }
            if (body.Scene == null || !body.Scene.Running) return;
            EditorGUILayout.LabelField("Forward speed (m/s)", vehicle.ForwardSpeed.ToString("F2"));
            EditorGUILayout.LabelField("Steering", vehicle.Steering.ToString("F2"));
            EditorGUILayout.LabelField("Gear", vehicle.Gear.ToString());
        }
    }

    public static class PySceneJson
    {
        public const string FileName = "py.scene.json";
        const string Command = "Studio/py/Export Scene World JSON...";

        public static bool CanExport => !EditorApplication.isPlayingOrWillChangePlaymode &&
            Selection.gameObjects.Length == 1 && Selection.activeGameObject &&
            (Selection.activeGameObject.TryGetComponent<PySceneWorld>(out _) ||
             Selection.activeGameObject.TryGetComponent<PlayableDirector>(out _) &&
             Selection.activeGameObject.GetComponentInParent<PySceneWorld>());

        [MenuItem(Command, true)]
        static bool Enabled() => CanExport;

        [MenuItem(Command)]
        static void Export()
        {
            string directory = EditorUtility.OpenFolderPanel("Export Py Scene World to an empty folder", "", "");
            if (string.IsNullOrEmpty(directory)) return;
            try
            {
                Write(directory);
            }
            catch (Exception error)
            {
                EditorUtility.DisplayDialog("Export Py Scene World", error.Message, "OK");
            }
        }

        public static void Write(string directory)
        {
            if (!CanExport) throw new InvalidOperationException("Py: select a Scene World or its binding director in Edit Mode.");
            var selected = Selection.activeGameObject;
            var world = selected.GetComponentInParent<PySceneWorld>();
            if (!world) throw new InvalidOperationException("Py: enable a Scene World on the actor hierarchy.");
            var candidates = selected == world.gameObject
                ? world.GetComponentsInChildren<PlayableDirector>()
                : selected.GetComponents<PlayableDirector>();
            PlayableDirector director = null;
            foreach (var item in candidates)
            {
                if (!item.isActiveAndEnabled || !(item.playableAsset is TimelineAsset) ||
                    item.GetComponentInParent<PySceneWorld>() != world) continue;
                if (director != null)
                    throw new InvalidOperationException("Py: select one binding director on its own GameObject under Scene World.");
                director = item;
            }
            if (!director) throw new InvalidOperationException("Py: assign one enabled Timeline director under Scene World.");
            Write(world, director, TlProjectSettings.instance.TicksPerSecond, directory);
        }

        public static void Write(PySceneWorld world, PlayableDirector director, uint rate, string directory)
        {
            if (!world || !director || !director.isActiveAndEnabled || director.GetComponentInParent<PySceneWorld>() != world)
                throw new ArgumentException("Py: select a binding director in this Scene World.");
            var lanes = CharacterTimeline.Read(world, director, rate, out int duration);
            var bodies = world.Describe(out var roster);
            var definitions = world.DescribeJoints(roster, out var links);
            var keys = new Dictionary<Component, string>();
            var file = new FileData
            {
                Version = links.Length == 0 ? 1 : 2,
                Joints = links.Length == 0 ? null : new Link[links.Length],
                Rate = rate,
                Duration = duration,
                Actors = new Actor[roster.Length],
                Tracks = new Binding[lanes.Count]
            };
            string Key(Component item)
            {
                var target = item.transform;
                var path = new Stack<string>();
                for (var node = target; node != world.transform; node = node.parent)
                {
                    if (string.IsNullOrWhiteSpace(node.name) || node.name.Contains("/") || node.name == "." || node.name == "..")
                        throw new ArgumentException($"Py: give {node.name} a nonempty name without slashes or relative path segments.");
                    path.Push(node.name);
                }
                string key = path.Count == 0 ? "." : string.Join("/", path);
                keys.Add(item, key);
                return key;
            }

            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i].Vehicle != null) file.Version = 4;
                else if (bodies[i].Profile != null && file.Version < 3) file.Version = 3;
                file.Actors[i] = new Actor { Key = Key(roster[i]), Body = bodies[i], Profile = bodies[i].Profile, Vehicle = bodies[i].Vehicle };
            }
            for (int i = 0; i < links.Length; i++)
            {
                var joint = definitions[i];
                joint.Build(bodies);
                file.Joints[i] = new Link
                {
                    Key = Key(links[i]),
                    BodyA = keys[roster[joint.BodyA]],
                    BodyB = keys[roster[joint.BodyB]],
                    Pivot = joint.Pivot,
                    Slider = joint.Slider
                };
            }
            var settings = Settings();
            for (int i = 0; i < lanes.Count; i++)
            {
                var lane = lanes[i];
                var type = lane.Windows[0].Clip.GetType();
                var binding = file.Tracks[i] = new Binding
                {
                    Target = keys[lane.Target],
                    Kind = type.Name,
                    Clips = new Clip[lane.Windows.Count]
                };
                for (int j = 0; j < binding.Clips.Length; j++)
                {
                    var window = lane.Windows[j];
                    binding.Clips[j] = new Clip
                    {
                        Start = window.Start,
                        End = window.End,
                        Value = JsonSerializer.SerializeToElement(window.Clip, type, settings)
                    };
                }
            }
            var json = JsonSerializer.Serialize(file, settings);
            var recording = Read(json);
            using var validation = recording.Open();
            using var output = new FileStream(Path.Combine(directory, FileName), FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(output);
            writer.Write(json);
        }
    }
}
