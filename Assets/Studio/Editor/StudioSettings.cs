using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Studio.Editor
{
    public sealed class StudioSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Studio/Studio Settings.asset";

        [Tooltip("Samples that Set Up All Demos does not import, written as package name / sample name. Leave out samples that build players, and tl's own Demo hub, because this window is the hub.")]
        public List<string> SamplesNotImported = new List<string>
        {
            "com.tl.unity / Demo hub",
            "com.tl.unity / Scene player IL2CPP and CoreCLR",
            "com.tl.unity / Kinds IL2CPP player",
            "com.tl.unity / Bullets IL2CPP player",
        };

        [Tooltip("Menu items inside imported samples that Set Up All Demos never runs: exports, and builders that need assets this project does not have.")]
        public List<string> MenuItemsNeverRun = new List<string>
        {
            "Tl Hello/Export Library (HelloTl.tlib)",
            "Tools/SA/Build Reactions Demo",
            "Tools/SA/Build Reactions Demo (UAL)",
        };

        [Tooltip("Menu items that build demos which are not package samples, run after the samples' own builders. Bond's playgrounds are built this way.")]
        public List<string> MoreBuilders = new List<string>
        {
            "Bond/Build Playground Scene",
            "Bond/Build Sv Lego Playground",
            "Bond/Build Influence Playground",
        };

        public static StudioSettings LoadOrCreate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<StudioSettings>(AssetPath);
            if (settings != null) return settings;
            settings = CreateInstance<StudioSettings>();
            if (!AssetDatabase.IsValidFolder("Assets/Studio")) AssetDatabase.CreateFolder("Assets", "Studio");
            AssetDatabase.CreateAsset(settings, AssetPath);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
