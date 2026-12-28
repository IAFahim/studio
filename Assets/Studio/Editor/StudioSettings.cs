using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Studio.Editor
{
    public sealed class StudioSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Studio/Studio Settings.asset";
        const int CurrentVersion = 3;
        internal const string TimelineUnitBuilder = "Bond/Build Timeline Unit Playground";
        internal const string ElementsBuilder = "Bond/Elements/Build Elements Playground";
        internal const string UalReactionsBuilder = "Tools/SA/Build Reactions Demo (UAL)";

        [Tooltip("Samples that Set Up All Demos does not import, written as package name / sample name. Leave out samples that build players, and tl's own Demo hub, because this window is the hub.")]
        public List<string> SamplesNotImported = new List<string>
        {
            "com.tl.unity / Demo hub",
            "com.tl.unity / Scene player IL2CPP and CoreCLR",
            "com.tl.unity / Kinds IL2CPP player",
            "com.tl.unity / Bullets IL2CPP player",
        };

        [Tooltip("Set Up All Demos runs only the menu items in imported samples whose name starts with Build; it never runs resets, rebuilds or exports. List here Build menu items it must not run either, such as builders that need assets this project does not have.")]
        public List<string> MenuItemsNeverRun = new List<string>
        {
            "Tl Hello/Export Library (HelloTl.tlib)",
            "Tools/SA/Build Reactions Demo",
        };

        [Tooltip("Menu paths for additional demos. Set Up All Demos can build missing Bond playgrounds. Run custom builders from their own menus.")]
        public List<string> MoreBuilders = new List<string>
        {
            "Bond/Build Playground Scene",
            "Bond/Build Sv Lego Playground",
            "Bond/Build Influence Playground",
            TimelineUnitBuilder,
            ElementsBuilder,
        };

        [SerializeField, HideInInspector] int version;

        public static StudioSettings LoadOrCreate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<StudioSettings>(AssetPath);
            if (settings != null)
            {
                settings.UpgradeSaved();
                return settings;
            }
            settings = CreateInstance<StudioSettings>();
            settings.version = CurrentVersion;
            if (!AssetDatabase.IsValidFolder("Assets/Studio")) AssetDatabase.CreateFolder("Assets", "Studio");
            AssetDatabase.CreateAsset(settings, AssetPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        void UpgradeSaved()
        {
            if (version >= CurrentVersion) return;
            if (version < 1) MenuItemsNeverRun.Remove(UalReactionsBuilder);
            if (!MoreBuilders.Contains(TimelineUnitBuilder)) MoreBuilders.Add(TimelineUnitBuilder);
            if (!MoreBuilders.Contains(ElementsBuilder)) MoreBuilders.Add(ElementsBuilder);
            version = CurrentVersion;
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
        }
    }
}
