using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Studio.Editor
{
    public sealed class StudioWindow : EditorWindow
    {
        const string SetupActionsKey = "Studio.SetupActions";
        const string SetupFailuresKey = "Studio.SetupFailures";

        [MenuItem("Studio/Demos", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<StudioWindow>("Studio");
            window.minSize = new Vector2(520f, 420f);
            window.Show();
        }

        [MenuItem("Studio/Set Up All Demos", priority = 1)]
        public static void SetUpAllDemos()
        {
            if (!CanSetUpDemos()) return;
            Open();
            StudioDemos.SetUpAll();
        }

        [MenuItem("Studio/Set Up All Demos", true)]
        static bool CanSetUpDemos() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Studio/Settings", priority = 2)]
        public static void SelectSettings()
        {
            Selection.activeObject = StudioSettings.LoadOrCreate();
        }

        void CreateGUI()
        {
            Rebuild();
        }

        void OnEnable() => EditorApplication.playModeStateChanged += PlayModeChanged;

        void OnDisable() => EditorApplication.playModeStateChanged -= PlayModeChanged;

        void PlayModeChanged(PlayModeStateChange _) => Rebuild();

        internal static void ShowSetupResult(List<string> actions, List<string> failures, bool append = false)
        {
            SaveResult(SetupActionsKey, actions, append);
            SaveResult(SetupFailuresKey, failures, append);
            if (HasOpenInstances<StudioWindow>()) GetWindow<StudioWindow>().Rebuild();
        }

        static void SaveResult(string key, List<string> lines, bool append)
        {
            var previous = append ? SessionState.GetString(key, "") : "";
            SessionState.SetString(key, string.Join("\n", new[] { previous, string.Join("\n", lines) }.Where(text => text.Length > 0)));
        }

        public void Rebuild()
        {
            rootVisualElement.Clear();
            var page = new ScrollView();
            page.style.paddingLeft = page.style.paddingRight = page.style.paddingTop = page.style.paddingBottom = 8f;
            rootVisualElement.Add(page);

            page.Add(Heading("Studio", 20));
            page.Add(Paragraph("Every library in one project. Open a demo and press Play. Edit a library under libs/ and every demo here runs your change."));
            var actions = Row();
            actions.Add(EditModeButton("Set Up All Demos", SetUpAllDemos));
            actions.Add(new Button(Rebuild) { text = "Refresh" });
            actions.Add(new Button(SelectSettings) { text = "Settings" });
            var animate = new Toggle("Play previews") { value = StudioPreview.Animate };
            animate.style.marginLeft = 8f;
            animate.labelElement.style.minWidth = 0f;
            animate.RegisterValueChangedCallback(change => StudioPreview.Animate = change.newValue);
            actions.Add(animate);
            page.Add(actions);

            if (EditorApplication.isPlayingOrWillChangePlaymode)
                page.Add(new HelpBox("Stop Play mode to open another demo.", HelpBoxMessageType.Info));
            AddSetupResult(page);

            page.Add(Heading("Showcase", 15));
            page.Add(ShowcaseCard());

            var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            if (demos.All(demo => !demo.Imported))
                page.Add(new HelpBox("No demo is set up yet. Click Set Up All Demos: it imports every library's samples and builds their scenes. It takes a few minutes.", HelpBoxMessageType.Info));

            foreach (var library in demos.GroupBy(demo => demo.Library))
            {
                page.Add(Heading(library.Key, 15));
                foreach (var demo in library)
                    page.Add(Card(demo));
            }

            page.Add(Heading("Needle", 15));
            page.Add(Paragraph("Needle runs in a separate Unity project. In Unity Hub, add libs/needle-cs/unity/NeedleDemo."));
        }

        static void AddSetupResult(VisualElement page)
        {
            if (StudioDemos.BuildPending)
                page.Add(new HelpBox("Building demos after Unity compiles the imported scripts.", HelpBoxMessageType.Info));
            var failures = SessionState.GetString(SetupFailuresKey, "");
            if (failures.Length > 0)
                page.Add(new HelpBox(failures, HelpBoxMessageType.Error));
            var actions = SessionState.GetString(SetupActionsKey, "");
            if (actions.Length > 0)
            {
                var details = new Foldout { text = "Demo setup results", value = false };
                details.Add(Paragraph(actions));
                page.Add(details);
            }
        }

        VisualElement ShowcaseCard()
        {
            var card = new VisualElement();
            card.style.marginBottom = 10f;
            card.style.paddingLeft = 6f;
            card.style.borderLeftWidth = 3f;
            card.style.borderLeftColor = new Color(0.95f, 0.64f, 0.23f);
            var title = new Label("Studio Showcase");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.Add(title);
            card.Add(Paragraph("Timelines, influence, crowds, and stats. The live panel follows the Leader, its influence field and crowd, and a Lego unit's health and power."));
            AddPreview(card, "studio", StudioShowcaseBuilder.ScenePath);
            var row = Row();
            if (StudioShowcaseBuilder.IsBuilt)
            {
                row.Add(EditModeButton("Open", () => StudioShowcaseBuilder.Open(false)));
                row.Add(EditModeButton("Play", () => StudioShowcaseBuilder.Open(true)));
                var rebuild = EditModeButton("Rebuild...", StudioShowcaseBuilder.Rebuild);
                rebuild.tooltip = "Rebuild the scene. Save it to keep the changes.";
                row.Add(rebuild);
            }
            else
            {
                row.Add(new Label("Not built yet."));
                row.Add(EditModeButton("Build", () => { StudioShowcaseBuilder.Build(); Rebuild(); }));
            }

            card.Add(row);
            return card;
        }

        VisualElement Card(StudioDemo demo)
        {
            var card = new VisualElement();
            card.style.marginBottom = 10f;
            card.style.paddingLeft = 6f;
            card.style.borderLeftWidth = 2f;
            card.style.borderLeftColor = new Color(0.35f, 0.55f, 0.85f);

            var title = new Label(demo.Title);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.Add(title);
            if (!string.IsNullOrEmpty(demo.Description)) card.Add(Paragraph(demo.Description));

            if (!demo.Imported)
            {
                var row = Row();
                row.Add(new Label("Not imported yet."));
                row.Add(EditModeButton("Import", () => StudioDemos.Import(demo.Package, demo.Title)));
                card.Add(row);
                return card;
            }

            foreach (var scene in demo.Scenes)
            {
                AddPreview(card, demo.Library, scene);
                var row = Row();
                row.Add(new Label(Path.GetFileNameWithoutExtension(scene)) { style = { minWidth = 200f } });
                row.Add(EditModeButton("Open", () => OpenScene(scene, false)));
                row.Add(EditModeButton("Play", () => OpenScene(scene, true)));
                card.Add(row);
            }

            if (demo.Scenes.Count == 0)
                card.Add(Paragraph(demo.HasBuilder ? "No scene yet. Set Up All Demos builds it."
                    : demo.Readme != null ? "This demo has no scene to build. Its README says how to run it."
                    : "This demo has no scene to build. Its files are in " + demo.Folder + "."));
            if (demo.Readme != null)
                card.Add(new Button(() => EditorUtility.OpenWithDefaultApp(demo.Readme)) { text = "Read how it works" });
            if (demo.Package != null)
                card.Add(EditModeButton("Reset Sample...", () => StudioDemos.ResetSample(demo.Package, demo.Title)));
            return card;
        }

        static void AddPreview(VisualElement card, string library, string scene)
        {
            var preview = StudioPreview.For(library, scene);
            if (preview != null) card.Add(preview);
        }

        static Button EditModeButton(string title, System.Action action)
        {
            var button = new Button(action) { text = title };
            button.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
            return button;
        }

        static void OpenScene(string scene, bool play)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scene);
            if (play) EditorApplication.EnterPlaymode();
        }

        static Label Heading(string text, int size)
        {
            var heading = new Label(text);
            heading.style.fontSize = size;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginTop = 10f;
            heading.style.marginBottom = 4f;
            return heading;
        }

        static Label Paragraph(string text)
        {
            var paragraph = new Label(text);
            paragraph.style.whiteSpace = WhiteSpace.Normal;
            paragraph.style.marginBottom = 4f;
            return paragraph;
        }

        static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 2f;
            return row;
        }
    }
}
