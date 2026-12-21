using System;
using Py.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public sealed class PyPhysicsBlocksWindow : EditorWindow
    {
        [SerializeField] PlayableDirector actor;
        [SerializeField] bool follow = true;
        [SerializeField] int start;
        [SerializeField] int length = 10;
        [SerializeField] int preset;
        [SerializeField] string selected;
        [SerializeField] string search = "";
        Vector2 scroll;
        string error;
        int lastTick = -1;

        [MenuItem("Studio/py/Physics Blocks")]
        public static void Open()
        {
            var current = TimelineEditor.inspectedDirector;
            if (!current && Selection.activeGameObject) current = Selection.activeGameObject.GetComponent<PlayableDirector>();
            ShowFor(current);
        }

        [MenuItem("CONTEXT/PlayableDirector/Physics Blocks")]
        static void Open(MenuCommand command) => ShowFor((PlayableDirector)command.context);

        public static void ShowFor(PlayableDirector director)
        {
            var window = GetWindow<PyPhysicsBlocksWindow>("Physics Blocks");
            window.minSize = new Vector2(305f, 385f);
            window.Assign(director);
            window.Show();
        }

        void Assign(PlayableDirector next)
        {
            actor = next;
            error = null;
            preset = 0;
            if (actor && actor.TryGetComponent<PyTimelinePresets>(out var palette) && palette.Presets != null)
                for (int i = 0; i < palette.Presets.Length; i++)
                    if (palette.Presets[i]) { preset = i + 1; break; }
            selected = null;
            start = actor ? Mathf.Max(0, TlPreview.TickOf(actor)) : 0;
            scroll = default;
            Repaint();
        }

        void OnInspectorUpdate()
        {
            if (!actor || !follow) return;
            int tick = TlPreview.TickOf(actor);
            if (lastTick == tick) return;
            lastTick = tick;
            Repaint();
        }

        void OnSelectionChange()
        {
            if (!Selection.activeGameObject) return;
            var next = Selection.activeGameObject.GetComponent<PlayableDirector>();
            if (next && next != actor && next.GetComponentInParent<PyTimelineScene>()) Assign(next);
        }

        static string Section(PyBlockGroup group) => group switch
        {
            PyBlockGroup.Dynamic => "Forces and motion",
            PyBlockGroup.Kinematic => "Platform motion",
            PyBlockGroup.Presets or PyBlockGroup.Body => "Collision",
            PyBlockGroup.Vehicle => "Vehicle controls",
            PyBlockGroup.Character => "Character controls",
            PyBlockGroup.Platformer => "Platformer abilities",
            _ => "Joint controls"
        };

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Actor", GUILayout.Width(35));
                var next = (PlayableDirector)EditorGUILayout.ObjectField(actor, typeof(PlayableDirector), true);
                if (next != actor) Assign(next);
                using (new EditorGUI.DisabledScope(!actor))
                    if (GUILayout.Button("Timeline", EditorStyles.toolbarButton, GUILayout.Width(70)))
                        TimelineEditor.GetOrCreateWindow().SetTimeline(actor);
            }
            if (!actor || !(actor.playableAsset is TimelineAsset timeline) || !actor.GetComponentInParent<PyTimelineScene>())
            {
                EditorGUILayout.HelpBox("Select a py actor with a Timeline, or choose a primitive, Character or Vehicle to create one.", MessageType.Info);
                if (GUILayout.Button("Create Physics Timeline from selection"))
                    EditorApplication.ExecuteMenuItem("Studio/py/Create Physics Timeline");
                return;
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(timeline.name, EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    follow = GUILayout.Toggle(follow, "At playhead", GUILayout.Width(96));
                    if (follow) start = Mathf.Max(0, TlPreview.TickOf(actor));
                    GUILayout.Label("Tick", GUILayout.Width(28));
                    using (new EditorGUI.DisabledScope(follow)) start = EditorGUILayout.IntField(start, GUILayout.MinWidth(45));
                    GUILayout.Label((start / (double)TlProjectSettings.instance.TicksPerSecond).ToString("0.00") + " s", GUILayout.Width(65));
                }
            }
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            PyPhysicsBlock choice = null;
            string section = null;
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                foreach (var item in PyPhysicsBlocks.All)
                {
                    if (!PyPhysicsBlocks.Compatible(actor, item)) continue;
                    var heading = Section(item.Group);
                    if (search.Length != 0 && item.Menu.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                        heading.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                        item.Hint.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (heading != section)
                    {
                        EditorGUILayout.Space(3);
                        EditorGUILayout.LabelField(heading, EditorStyles.boldLabel);
                        section = heading;
                    }
                    bool active = selected == item.Menu;
                    var row = EditorGUILayout.GetControlRect(false, 24f);
                    if (Event.current.type == EventType.Repaint && active)
                        EditorGUI.DrawRect(row, new Color(0.12f, 0.54f, 0.78f, 0.38f));
                    if (GUI.Button(row, new GUIContent("  " + item.Name, item.Hint), EditorStyles.label))
                    {
                        selected = item.Menu;
                        length = item.Length;
                        error = null;
                        GUI.FocusControl(null);
                        Repaint();
                        GUIUtility.ExitGUI();
                    }
                    var time = new Rect(row.xMax - 70f, row.y + 2, 65, 20);
                    GUI.Label(time, item.Length + " ticks", EditorStyles.miniLabel);
                    if (active) choice = item;
                }
                if (section == null)
                    EditorGUILayout.HelpBox(search.Length != 0 ? "No matching physics blocks." :
                        "Assign the py asset on this actor and enable its authoring component.", MessageType.Info);
            }
            if (choice == null)
            {
                EditorGUILayout.HelpBox("Pick a block, set its length, then add it. Use the clip Inspector to tune the effect.", MessageType.Info);
                return;
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(choice.Name, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(choice.Hint, EditorStyles.wordWrappedLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Length in ticks", GUILayout.Width(100));
                    length = EditorGUILayout.IntField(length);
                    if (GUILayout.Button("Default", EditorStyles.miniButton, GUILayout.Width(59))) length = choice.Length;
                }
                if (choice.Group == PyBlockGroup.Presets) Presets(choice);
                string problem = PyPhysicsBlocks.Check(actor, choice, start, length, preset);
                if (problem != null || !string.IsNullOrEmpty(error))
                    EditorGUILayout.HelpBox(problem ?? error, MessageType.Warning);
                using (new EditorGUI.DisabledScope(problem != null))
                {
                    if (GUILayout.Button($"Add {choice.Name} at tick {start}", GUILayout.Height(30)))
                    {
                        Insert(choice);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        internal void SelectPreset(PlayableDirector director, int slot)
        {
            if (actor != director) return;
            preset = slot;
            error = null;
            Repaint();
        }

        void Presets(PyPhysicsBlock choice)
        {
            var palette = actor.GetComponent<PyTimelinePresets>();
            var items = palette && palette.Presets != null ? palette.Presets : Array.Empty<PyBodyAsset>();
            var names = new string[items.Length + 1];
            names[0] = "0   Original";
            for (int i = 0; i < items.Length; i++)
                names[i + 1] = $"{i + 1}   " + (items[i] ? items[i].name : "Unassigned");
            preset = EditorGUILayout.Popup("Preset", Mathf.Clamp(preset, 0, items.Length), names);
            var source = preset == 0 ? actor.GetComponent<PyBodyAuthoring>().Body : items[preset - 1];
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!source || EditorApplication.isPlayingOrWillChangePlaymode))
                    if (GUILayout.Button(new GUIContent("New preset…", "Copy the selected preset into a new Body asset.")))
                        PyPresetCreator.Open(this, actor, source, choice);
                using (new EditorGUI.DisabledScope(!source))
                    if (GUILayout.Button("Edit asset")) Selection.activeObject = source;
                if (GUILayout.Button("Select actor")) Selection.activeGameObject = actor.gameObject;
            }
            if (items.Length == 0)
                EditorGUILayout.HelpBox("Slot 0 restores the original body. Choose New preset to create a variation.", MessageType.Info);
        }

        void Insert(PyPhysicsBlock choice)
        {
            if (TimelineEditor.inspectedDirector != actor) TimelineEditor.GetOrCreateWindow().SetTimeline(actor);
            if (!PyPhysicsBlocks.TryAdd(actor, choice, start, length, preset, out _, out error, selectClip: true)) return;
            TimelineEditor.Refresh(RefreshReason.ContentsAddedOrRemoved);
            if (actor.playableGraph.IsValid()) actor.RebuildGraph();
            if (AnimationMode.InAnimationMode()) PyTimelinePreview.Refresh(actor);
            selected = null;
            error = null;
        }
    }
}
