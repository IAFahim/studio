using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Studio.Editor
{
    public sealed class StudioWindow : EditorWindow
    {
        const string SetupActionsKey = "Studio.SetupActions";
        const string SetupFailuresKey = "Studio.SetupFailures";
        [SerializeField] string searchText = "";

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
            var toolbar = Row();
            toolbar.style.marginLeft = toolbar.style.marginTop = toolbar.style.marginRight = 8;
            toolbar.style.flexShrink = 0;
            toolbar.Add(Heading("Studio", 18));
            var search = new ToolbarSearchField { name = "studio-search", tooltip = "Find a library, demo or mechanic" };
            search.style.marginLeft = 12;
            search.style.flexGrow = 1;
            search.SetValueWithoutNotify(searchText);
            toolbar.Add(search);
            var count = new Label { name = "studio-count" };
            count.style.marginLeft = 6;
            toolbar.Add(count);
            rootVisualElement.Add(toolbar);
            var page = new ScrollView();
            page.style.paddingLeft = page.style.paddingRight = page.style.paddingTop = page.style.paddingBottom = 8f;
            rootVisualElement.Add(page);

            page.Add(Paragraph("Search for a library or mechanic. Open a physics Timeline and drag the playhead in Edit mode."));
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

            var manifests = StudioManifest.Installed();
            var host = StudioManifest.Load(".");
            page.Add(LibraryLabel("Showcase"));
            page.Add(ShowcaseCard(host));

            var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            if (demos.All(demo => !demo.Imported || demo.OpenTimeline != null && demo.Scenes.Count == 0))
                page.Add(new HelpBox("No demo is set up yet. Click Set Up All Demos: it imports every library's samples and builds their scenes. It takes a few minutes.", HelpBoxMessageType.Info));

            foreach (var library in demos.GroupBy(demo => demo.Library))
            {
                page.Add(LibraryLabel(library.Key));
                foreach (var demo in library)
                {
                    var manifest = host;
                    if (demo.Package != null) manifests.TryGetValue(demo.Package, out manifest);
                    if (demo.Scenes.Count > 0)
                    {
                        foreach (var scene in demo.Scenes)
                            page.Add(Card(demo, scene, manifest?.Match(demo.Title, scene), demo.Scenes.Count > 1));
                    }
                    else
                    {
                        var entries = manifest?.Find(demo.Title).ToList() ?? new List<StudioCard>();
                        if (entries.Count == 0) entries.Add(null);
                        foreach (var entry in entries)
                            page.Add(Card(demo, null, entry, entries.Count > 1));
                    }
                }
            }

            page.Add(LibraryLabel("Needle"));
            var needle = StudioManifest.Load("libs/needle-cs/unity/com.needle.inference");
            if (needle?.demos != null)
                foreach (var entry in needle.demos)
                    if (!string.IsNullOrWhiteSpace(entry?.sample))
                        page.Add(Header(entry.sample, entry, ""));
            var needleInfo = Paragraph("Needle runs in a separate Unity project. In Unity Hub, add libs/needle-cs/unity/NeedleDemo.");
            needleInfo.name = "studio-library-info";
            page.Add(needleInfo);
            var noMatch = Paragraph("No demos found. Try a library name or a shorter search.");
            page.Add(noMatch);
            void Apply(string text)
            {
                searchText = text;
                int matches = Filter(page, text);
                count.text = matches == 1 ? "1 demo" : matches + " demos";
                noMatch.style.display = matches == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                page.scrollOffset = Vector2.zero;
            }
            search.RegisterValueChangedCallback(change => Apply(change.newValue));
            Apply(searchText);
        }

        static Label LibraryLabel(string title)
        {
            var heading = Heading(title, 15);
            heading.name = "studio-library";
            return heading;
        }

        internal static int Filter(ScrollView page, string query)
        {
            var terms = (query ?? "").Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            int matches = 0;
            Label library = null;
            foreach (var child in page.Children())
            {
                if (child.name == "studio-library")
                {
                    library = (Label)child;
                    library.style.display = terms.Length == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }
                else if (child.name == "studio-library-info" && library != null)
                    child.style.display = library.style.display;
                else if (child.name == "studio-card")
                {
                    var words = (library?.text ?? "") + " " + child.userData;
                    bool show = true;
                    foreach (var term in terms)
                        if (words.IndexOf(term, System.StringComparison.OrdinalIgnoreCase) < 0) { show = false; break; }
                    child.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                    child.Q<StudioPreview>()?.SetFiltered(!show);
                    if (!show) continue;
                    if (library != null) library.style.display = DisplayStyle.Flex;
                    matches++;
                }
            }
            return matches;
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

        VisualElement ShowcaseCard(StudioManifest host)
        {
            var card = Header("Studio Showcase", host?.Match("Studio Showcase", StudioShowcaseBuilder.ScenePath), "");
            card.style.borderLeftColor = new Color(0.95f, 0.64f, 0.23f);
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

        VisualElement Card(StudioDemo demo, string scene, StudioCard entry, bool multiple)
        {
            var title = multiple || demo.OpenTimeline != null ? Path.GetFileNameWithoutExtension(scene ?? entry?.scene) : demo.Title;
            if (demo.SampleScene != null)
                entry = new StudioCard
                {
                    media = entry?.media,
                    shows = "Animation Studio pairs a live mannequin with a crowd of up to 60,000.",
                    changes = "Compare CPU, GPU, shared poses and cached clips. The counters distinguish 3D models, cards and live poses.",
                    tryIt = "In IK, drag the target. Select Inspect and Move step, then toggle Plant feet to compare contact."
                };
            var card = Header(string.IsNullOrWhiteSpace(title) ? demo.Title : title, entry, demo.Description);
            if (demo.SampleScene != null && entry.media != null)
                AddLine(card, "Preview", "The recording shows the original sample. Play opens Animation Studio.");

            if (!demo.Imported)
            {
                var row = Row();
                row.Add(new Label("Not imported yet."));
                row.Add(EditModeButton("Import", () => StudioDemos.Import(demo.Package, demo.Title)));
                card.Add(row);
                return card;
            }

            var buttons = Row();
            buttons.style.flexWrap = Wrap.Wrap;
            if (demo.OpenTimeline != null)
            {
                buttons.Add(EditModeButton(scene == null ? "Build and open" : "Open", () =>
                {
                    demo.OpenTimeline();
                    if (scene == null) Rebuild();
                }));
                if (scene != null) buttons.Add(EditModeButton("Play", () => OpenScene(scene, true)));
            }
            else if (scene != null)
            {
                buttons.Add(EditModeButton("Open", () => OpenScene(scene, false)));
                buttons.Add(EditModeButton("Play", () => OpenScene(scene, true)));
                if (demo.SampleScene != null)
                    buttons.Add(EditModeButton("Open sample", () => OpenScene(demo.SampleScene, false)));
                if (demo.PreviousScene != null && Path.GetFileName(scene) == Path.GetFileName(demo.PreviousScene))
                    buttons.Add(EditModeButton("Open older scene", () => OpenScene(demo.PreviousScene, false)));
                if (scene == StudioPyGrabBuilder.ScenePath)
                    buttons.Add(EditModeButton("Grab settings", () => SelectAsset(StudioPyGrabBuilder.SettingsPath)));
                if (scene == StudioPySurfacesBuilder.ScenePath)
                    buttons.Add(EditModeButton("Surface settings", () => SelectAsset(StudioPySurfacesBuilder.SettingsPath)));
                if (scene == StudioInputLabBuilder.ScenePath)
                {
                    buttons.Add(EditModeButton("Moves", () => SelectLabAsset("Moves.asset")));
                    buttons.Add(EditModeButton("Controls", () => SelectLabAsset("Controls.inputactions")));
                    buttons.Add(EditModeButton("Lab settings", () => SelectLabAsset("Lab Settings.asset")));
                }
            }

            if (demo.Scenes.Count == 0 && demo.OpenTimeline == null)
                card.Add(Paragraph(demo.HasBuilder ? "No scene yet. Set Up All Demos builds it."
                    : demo.Readme != null ? "This demo has no scene to build. Its README says how to run it."
                    : "This demo has no scene to build. Its files are in " + demo.Folder + "."));
            if (demo.Readme != null)
                buttons.Add(new Button(() => EditorUtility.OpenWithDefaultApp(demo.Readme)) { text = "Read how it works" });
            if (demo.Package != null)
            {
                var reset = EditModeButton("Reset Sample...", () => StudioDemos.ResetSample(demo.Package, demo.Title));
                reset.style.marginLeft = StyleKeyword.Auto;
                buttons.Add(reset);
            }
            if (buttons.childCount > 0) card.Add(buttons);
            return card;
        }

        static void SelectLabAsset(string file) => SelectAsset(StudioInputLabBuilder.Folder + "/" + file);

        static void SelectAsset(string path)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (!asset)
            {
                Debug.LogError("Missing " + path + ". Restore the asset or rebuild the demo before editing.");
                return;
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        static VisualElement Header(string title, StudioCard entry, string description)
        {
            var card = new VisualElement { name = "studio-card" };
            card.userData = $"{title} {description} {entry?.sample} {entry?.scene} {entry?.shows} {entry?.changes} {entry?.tryIt}";
            card.style.maxWidth = StudioPreview.MaxWidth + 13;
            card.style.marginBottom = 18;
            card.style.flexShrink = 0;
            card.style.paddingLeft = 10;
            card.style.borderLeftWidth = 3;
            card.style.borderLeftColor = new Color(0.35f, 0.64f, 0.9f);
            var label = Heading(title, 14);
            label.name = "studio-title";
            label.style.marginTop = 0;
            card.Add(label);
            card.Add(new StudioPreview(entry));
            if (entry == null)
            {
                if (!string.IsNullOrWhiteSpace(description)) card.Add(Paragraph(description));
                return card;
            }
            AddLine(card, "Shows", entry.shows);
            AddLine(card, "Changes", entry.changes);
            AddLine(card, "Try it", entry.tryIt);
            return card;
        }

        static void AddLine(VisualElement card, string heading, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var row = Row();
            row.style.alignItems = Align.FlexStart;
            var key = new Label(heading);
            key.style.width = 68;
            key.style.flexShrink = 0;
            key.style.unityFontStyleAndWeight = FontStyle.Bold;
            var value = Paragraph(text);
            value.enableRichText = false;
            value.style.flexShrink = 1;
            value.style.minWidth = 0;
            row.Add(key);
            row.Add(value);
            card.Add(row);
        }

        static Button EditModeButton(string title, System.Action action)
        {
            var button = new Button(action) { text = title };
            button.style.minWidth = 60;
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
