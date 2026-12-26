using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Studio.Authoring
{
    sealed class JsonExportWindow : EditorWindow
    {
        readonly List<(IJsonExport Exporter, Button Button, HelpBox Error)> choices = new();
        HelpBox result;

        [MenuItem("Studio/Export JSON...", priority = 20)]
        static void Open()
        {
            var window = GetWindow<JsonExportWindow>("Export JSON");
            window.minSize = new Vector2(340, 215);
            window.Show();
        }

        void OnEnable()
        {
            EditorApplication.playModeStateChanged += PlayModeChanged;
            EditorSceneManager.activeSceneChangedInEditMode += SceneChanged;
            Undo.undoRedoPerformed += Refresh;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            EditorSceneManager.activeSceneChangedInEditMode -= SceneChanged;
            Undo.undoRedoPerformed -= Refresh;
        }

        void PlayModeChanged(PlayModeStateChange _) => OnSelectionChange();
        void SceneChanged(Scene previous, Scene current) => OnSelectionChange();
        void OnFocus() => Refresh();
        void OnProjectChange() => Refresh();
        void OnHierarchyChange() => Refresh();

        void OnSelectionChange()
        {
            if (result != null) result.style.display = DisplayStyle.None;
            Refresh();
        }

        void CreateGUI()
        {
            var catalog = JsonExportCatalog.Shared;
            choices.Clear();
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = root.style.paddingRight = 8;
            root.style.paddingTop = root.style.paddingBottom = 8;

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            var heading = new Label("Choose an exporter");
            heading.style.fontSize = 15;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.flexGrow = 1;
            header.Add(heading);
            header.Add(new Button(Refresh) { text = "Refresh", tooltip = "Check the current editing context again." });
            root.Add(header);

            var list = new ScrollView();
            list.style.flexGrow = 1;
            root.Add(list);
            if (catalog.Exporters.Count == 0 && catalog.Issues.Count == 0)
            {
                list.Add(new HelpBox("Install a package with a Studio JSON exporter to see it here.", HelpBoxMessageType.Info));
                return;
            }

            var guide = new Label("Select compatible content to enable export. Choose a parent folder to create a new folder named after the exporter ID.");
            guide.style.whiteSpace = WhiteSpace.Normal;
            guide.style.marginTop = guide.style.marginBottom = 6;
            list.Add(guide);
            foreach (string issue in catalog.Issues)
                list.Add(new HelpBox(issue, HelpBoxMessageType.Error));
            foreach (var exporter in catalog.Exporters)
                AddChoice(list, exporter);

            result = new HelpBox("", HelpBoxMessageType.Info);
            result.style.display = DisplayStyle.None;
            result.style.flexShrink = 0;
            root.Add(result);
            Refresh();
        }

        void AddChoice(ScrollView list, IJsonExport exporter)
        {
            string id = exporter.Id;
            var row = new Box();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4;
            var title = new VisualElement();
            title.style.flexGrow = title.style.flexShrink = 1;
            var name = new Label(exporter.DisplayName);
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.whiteSpace = WhiteSpace.Normal;
            title.Add(name);
            var owner = new Label(id);
            owner.style.fontSize = 11;
            owner.style.whiteSpace = WhiteSpace.Normal;
            owner.style.opacity = 0.8f;
            title.Add(owner);
            row.Add(title);
            var button = new Button(() => ChooseFolder(id));
            button.style.width = 94;
            button.style.height = 28;
            row.Add(button);
            list.Add(row);
            var issue = new HelpBox("", HelpBoxMessageType.Error);
            list.Add(issue);
            choices.Add((exporter, button, issue));
        }

        void Refresh()
        {
            foreach (var (exporter, button, issue) in choices)
            {
                bool available;
                try
                {
                    available = exporter.CanExport;
                    issue.style.display = DisplayStyle.None;
                }
                catch (Exception error)
                {
                    available = false;
                    issue.text = error.Message;
                    issue.style.display = DisplayStyle.Flex;
                }
                button.SetEnabled(available);
                button.text = available ? "Export..." : "Unavailable";
            }
        }

        void ChooseFolder(string id)
        {
            result.style.display = DisplayStyle.None;
            try
            {
                string parent = EditorUtility.OpenFolderPanel($"Create {id} inside this folder", "", "");
                if (string.IsNullOrEmpty(parent)) return;
                string path = JsonExportCatalog.Shared.Export(id, parent);
                result.text = $"Exported to {path}";
                result.messageType = HelpBoxMessageType.Info;
            }
            catch (Exception error)
            {
                result.text = $"Cannot export {id}. {error.Message}";
                result.messageType = HelpBoxMessageType.Error;
            }
            result.style.display = DisplayStyle.Flex;
            Refresh();
        }
    }
}
