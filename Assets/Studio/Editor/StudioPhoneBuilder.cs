using System;
using Studio.Showcase;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Studio.Editor
{
    public static class StudioPhoneBuilder
    {
        public static void Build()
        {
            var output = Environment.GetEnvironmentVariable("STUDIO_PHONE_APK");
            if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("Set STUDIO_PHONE_APK to the output APK path");
            StudioShowcaseBuilder.BuildMissing();
            var scene = EditorSceneManager.OpenScene(StudioShowcaseBuilder.ScenePath);
            var showcase = UnityEngine.Object.FindAnyObjectByType<StudioShowcase>();
            if (showcase == null) throw new InvalidOperationException("Studio Showcase is missing");
            new GameObject("Phone benchmark").AddComponent<StudioPhoneBench>().Showcase = showcase;
            var benchScene = StudioShowcaseBuilder.Folder + "/Studio Phone.unity";
            if (!EditorSceneManager.SaveScene(scene, benchScene)) throw new InvalidOperationException("Could not save the benchmark scene");

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.iafahim.studio.phonebench");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { benchScene },
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            Debug.Log($"Studio Android build {summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            if (summary.result != BuildResult.Succeeded || summary.totalWarnings != 0)
                throw new InvalidOperationException("Studio Android build did not complete cleanly");
        }
    }
}
