using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Phone
{
    sealed class PhoneAnimationMenu
    {
        readonly UIDocument document;
        readonly VisualElement root;
        readonly VisualElement chooser;
        readonly Button open;
        readonly Dictionary<int, Button> scenes = new Dictionary<int, Button>();
        readonly Action<int> navigate;
        Rect safe;
        Vector2Int size;

        public PhoneAnimationMenu(PhoneLauncher launcher, Action<int> navigate, Action tour)
        {
            this.navigate = navigate;
            document = launcher.Menu;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;
            root = document.rootVisualElement.Q("phone-nav");
            chooser = root.Q("chooser");
            open = root.Q<Button>("open");
            open.clicked += () => Expand(chooser.ClassListContains("closed"));
            Add("studio", launcher.Animation);
            Add("timeline", launcher.Clips);
            Add("matching", launcher.Matching);
            Add("reactions", launcher.Reactions);
            Add("home", launcher.Showcase);
            chooser.Q<Button>("tour").clicked += () =>
            {
                Expand(false);
                tour();
            };
            root.style.display = DisplayStyle.None;
        }

        void Add(string name, int scene)
        {
            var button = chooser.Q<Button>(name);
            if (scene <= 0)
            {
                button.style.display = DisplayStyle.None;
                return;
            }
            scenes.Add(scene, button);
            button.clicked += () =>
            {
                Expand(false);
                navigate(scene);
            };
        }

        void Expand(bool expanded)
        {
            chooser.EnableInClassList("closed", !expanded);
            open.text = expanded ? "Close" : "SA ›";
        }

        public void Show(int scene)
        {
            Expand(false);
            root.style.display = scenes.ContainsKey(scene) ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var entry in scenes) entry.Value.EnableInClassList("selected", entry.Key == scene);
            Resize();
        }

        public void Resize()
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (size == screen && safe == Screen.safeArea) return;
            size = screen;
            safe = Screen.safeArea;
            float scale = Mathf.Max(.1f, Mathf.Min(safe.width, safe.height) / 720f);
            document.panelSettings.scale = scale;
            root.style.right = 14 + (size.x - safe.xMax) / scale;
            root.style.top = 14 + (size.y - safe.yMax) / scale;
        }
    }
}
