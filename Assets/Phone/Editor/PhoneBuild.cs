#if UNITY_ANDROID
using System;
using System.Linq;
using Studio.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Phone.Editor
{
    public static class PhoneBuild
    {
        internal const string App = "com.iafahim.studiophone";
        internal const string Launcher = "Assets/Phone/Launcher.unity";

        static PanelSettings MenuSettings()
        {
            const string path = "Assets/Samples/Studio Animation/Phone menu.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (settings) return settings;
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.sortingOrder = 500;
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Studio/AnimationLab/Stage.tss");
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            return settings;
        }

        public static void Android()
        {
            var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            StudioCrowdMesh.Prepare(demos);
            demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            var all = demos.Where(demo => demo.Library != "sv" && demo.Library != "inp")
                .SelectMany(demo => demo.Scenes).Distinct().ToArray();
            var additional = demos.Where(demo => demo.Library == "sv" || demo.Library == "inp")
                .OrderBy(demo => demo.Library == "inp").SelectMany(demo => demo.Scenes);
            const string legacy = "Assets/ReactionsDemo/ReactionsDemoUAL.unity";
            var current = all.Any(path => path.StartsWith("Assets/Samples/", StringComparison.Ordinal)
                && path.EndsWith("/ReactionsDemoUAL.unity", StringComparison.Ordinal));
            var paths = all.Where(path => !current || path != legacy)
                .OrderBy(path => path.EndsWith("/ReactionsDemoUAL.unity", StringComparison.Ordinal));
            var scenes = new[] { Launcher }.Concat(paths).Append(StudioShowcaseBuilder.ScenePath).Concat(additional).Distinct().ToArray();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var launcher = new GameObject("Studio Phone").AddComponent<PhoneLauncher>();
            launcher.Showcase = Array.IndexOf(scenes, StudioShowcaseBuilder.ScenePath);
            launcher.Animation = Array.FindIndex(scenes, path => path.EndsWith("/Studio Animation/Showcase.unity", StringComparison.Ordinal));
            if (launcher.Animation > 0)
            {
                launcher.Clips = Array.FindIndex(scenes, path => path.EndsWith("/Clip Switcher.unity", StringComparison.Ordinal));
                launcher.Matching = Array.FindIndex(scenes, path => path.EndsWith("/Motion Matching Demo.unity", StringComparison.Ordinal));
                launcher.Reactions = Array.FindIndex(scenes, path => path.EndsWith("/ReactionsDemoUAL.unity", StringComparison.Ordinal));
                var key = new GameObject("Character fill");
                key.transform.SetParent(launcher.transform, false);
                key.transform.rotation = Quaternion.Euler(34, 203, 0);
                launcher.Fill = key.AddComponent<Light>();
                launcher.Fill.type = LightType.Directional;
                launcher.Fill.color = new Color(.9f, .96f, 1f);
                launcher.Fill.intensity = 1.65f;
                launcher.Fill.shadows = LightShadows.Hard;
                launcher.Fill.enabled = false;
            }
            launcher.SquareFields = demos.Where(demo => demo.Library == "grid-influence").SelectMany(demo => demo.Scenes)
                .Select(path => Array.IndexOf(scenes, path)).ToArray();
            var hasFields = new[] { "Read", "Territory", "Stealth" }.All(name =>
                launcher.SquareFields.Any(index => index > 0 && scenes[index].EndsWith("/" + name + ".unity", StringComparison.Ordinal)));
            if (launcher.Animation > 0 || hasFields)
            {
                launcher.Menu = launcher.gameObject.AddComponent<UIDocument>();
                launcher.Menu.panelSettings = MenuSettings();
                launcher.Menu.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Phone/PhoneMenu.uxml");
                if (!launcher.Menu.visualTreeAsset) throw new BuildFailedException("Missing the animation navigation layout.");
            }
            launcher.FullHeight = scenes.Select((path, index) => (path, index))
                .Where(entry => entry.path.EndsWith("/Motion Matching Demo.unity", StringComparison.Ordinal))
                .Select(entry => entry.index).ToArray();
            if (!EditorSceneManager.SaveScene(scene, Launcher)) throw new BuildFailedException("Could not write phone launcher.");
            for (int i = 0; i < scenes.Length; i++) Debug.Log($"PHONE_SCENE {i} {scenes[i]}");

            var hasDancers = scenes.Any(path => path.EndsWith("/Crowd demo/Scenes/Crowd Demo.unity", StringComparison.Ordinal));
            var defines = new System.Collections.Generic.List<string>();
            if (hasDancers) defines.Add("STUDIO_PHONE_TIMELINE");
            if (hasFields)
            {
                defines.Add("STUDIO_PHONE_FIELDS");
                Debug.Log("PHONE_FIELDS " + string.Join(" ", launcher.SquareFields));
            }
            var android = NamedBuildTarget.Android;
            var id = PlayerSettings.GetApplicationIdentifier(android);
            var backend = PlayerSettings.GetScriptingBackend(android);
            var architectures = PlayerSettings.Android.targetArchitectures;
            var preTransform = PlayerSettings.vulkanEnablePreTransform;
            var variant = PlayerSettings.GetManagedCodeVariant(android);
            BuildReport report;
            try
            {
                PlayerSettings.vulkanEnablePreTransform = false;
                PlayerSettings.SetApplicationIdentifier(android, App);
                PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.SetManagedCodeVariant(android, ManagedCodeVariant.Checked);
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = "Builds/studio.apk",
                    target = BuildTarget.Android,
                    extraScriptingDefines = defines.ToArray(),
                    options = BuildOptions.Development
                });
            }
            finally
            {
                PlayerSettings.vulkanEnablePreTransform = preTransform;
                PlayerSettings.SetManagedCodeVariant(android, variant);
                PlayerSettings.Android.targetArchitectures = architectures;
                PlayerSettings.SetScriptingBackend(android, backend);
                PlayerSettings.SetApplicationIdentifier(android, id);
            }

            Debug.Log($"PHONE_BUILD {report.summary.result} {report.summary.totalErrors} errors");
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new BuildFailedException($"Android build reported {report.summary.totalErrors} errors.");
        }
    }
}
#endif
