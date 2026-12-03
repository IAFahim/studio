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
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            StudioDemos.SetUpAll();
        }

        [MenuItem("Studio/Settings", priority = 2)]
        public static void SelectSettings()
        {
            Selection.activeObject = StudioSettings.LoadOrCreate();
        }

        void CreateGUI()
        {
            Rebuild();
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
            actions.Add(new Button(() => { SetUpAllDemos(); Rebuild(); }) { text = "Set Up All Demos" });
            actions.Add(new Button(Rebuild) { text = "Refresh" });
            actions.Add(new Button(SelectSettings) { text = "Settings" });
            page.Add(actions);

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
            card.Add(Paragraph("Every library in one scene: a tl timeline leads the orange Leader, Gi holds its pull field, bond walks 600 followers up it, sv keeps a Lego unit's state while a bond rule watches it, and tl.unity.ui draws the live panel."));
            var row = Row();
            if (StudioShowcaseBuilder.IsBuilt)
            {
                row.Add(new Button(() => StudioShowcaseBuilder.Open(false)) { text = "Open" });
                row.Add(new Button(() => StudioShowcaseBuilder.Open(true)) { text = "Play" });
            }
            else
            {
                row.Add(new Label("Not built yet."));
                row.Add(new Button(() => { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) StudioShowcaseBuilder.Build(); Rebuild(); }) { text = "Build" });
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
                row.Add(new Button(() => { StudioDemos.Import(demo.Package, demo.Title); Rebuild(); }) { text = "Import" });
                card.Add(row);
                return card;
            }

            foreach (var scene in demo.Scenes)
            {
                var row = Row();
                row.Add(new Label(Path.GetFileNameWithoutExtension(scene)) { style = { minWidth = 200f } });
                row.Add(new Button(() => OpenScene(scene, false)) { text = "Open" });
                row.Add(new Button(() => OpenScene(scene, true)) { text = "Play" });
                card.Add(row);
            }

            if (demo.Scenes.Count == 0)
                card.Add(Paragraph(demo.HasBuilder ? "No scene yet. Set Up All Demos builds it."
                    : demo.Readme != null ? "This demo has no scene to build. Its README says how to run it."
                    : "This demo has no scene to build. Its files are in " + demo.Folder + "."));
            if (demo.Readme != null)
                card.Add(new Button(() => EditorUtility.OpenWithDefaultApp(demo.Readme)) { text = "Read how it works" });
            return card;
        }

        static void OpenScene(string scene, bool play)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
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
