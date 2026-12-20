#if UNITY_ANDROID
using System;
using System.Linq;
using Studio.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Phone.Editor
{
    public static class PhoneBuild
    {
        internal const string App = "com.iafahim.studiophone";
        internal const string Launcher = "Assets/Phone/Launcher.unity";

        public static void Android()
        {
            var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            StudioCrowdMesh.Prepare(demos);
            demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            var paths = demos.SelectMany(demo => demo.Scenes);
            var scenes = new[] { Launcher }.Concat(paths).Append(StudioShowcaseBuilder.ScenePath).Distinct().ToArray();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var launcher = new GameObject("Studio Phone").AddComponent<PhoneLauncher>();
            launcher.Showcase = Array.IndexOf(scenes, StudioShowcaseBuilder.ScenePath);
            launcher.Animation = Array.FindIndex(scenes, path => path.EndsWith("/Studio Animation/Showcase.unity", StringComparison.Ordinal));
            launcher.SquareFields = demos.Where(demo => demo.Library == "grid-influence").SelectMany(demo => demo.Scenes)
                .Select(path => Array.IndexOf(scenes, path)).ToArray();
            launcher.FullHeight = scenes.Select((path, index) => (path, index))
                .Where(entry => entry.path.EndsWith("/Motion Matching Demo.unity", StringComparison.Ordinal))
                .Select(entry => entry.index).ToArray();
            if (!EditorSceneManager.SaveScene(scene, Launcher)) throw new BuildFailedException("Could not write phone launcher.");
            for (int i = 0; i < scenes.Length; i++) Debug.Log($"PHONE_SCENE {i} {scenes[i]}");

            var hasDancers = scenes.Any(path => path.EndsWith("/Crowd demo/Scenes/Crowd Demo.unity", StringComparison.Ordinal));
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
                    extraScriptingDefines = hasDancers ? new[] { "STUDIO_PHONE_TIMELINE" } : Array.Empty<string>(),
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
