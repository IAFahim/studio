using System;
using System.IO;
using Studio.Frent.Probe;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Studio.Editor
{
    public static class FrentPlayer
    {
        const string Scene = "Assets/Studio/FrentProbe/FrentProbe.unity";

        public static void Build()
        {
            string wanted = "IL2CPP";
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-frentBackend")
                    wanted = args[i + 1];
            ScriptingImplementation backend = Find(wanted);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Frent Probe").AddComponent<FrentProbe>();
            EditorSceneManager.SaveScene(scene, Scene);

            bool windows = Application.platform == RuntimePlatform.WindowsEditor;
            BuildTarget target = windows ? BuildTarget.StandaloneWindows64 : BuildTarget.StandaloneLinux64;
            string output = Path.Combine("Builds", "Frent", wanted, windows ? "Frent.exe" : "Frent.x86_64");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = output,
                target = target,
            });
            Debug.Log("FRENT_BUILD " + wanted + " " + report.summary.result + " errors=" + report.summary.totalErrors + " warnings=" + report.summary.totalWarnings);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        static ScriptingImplementation Find(string name)
        {
            foreach (ScriptingImplementation value in Enum.GetValues(typeof(ScriptingImplementation)))
                if (value.ToString().IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return value;
            throw new InvalidOperationException("This editor has no scripting backend named " + name);
        }
    }
}
