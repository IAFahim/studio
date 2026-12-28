using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

public static class ImportCheck
{
    const string CodeLoads = "ImportCheck.CodeLoads";
    const string QuietUpdates = "ImportCheck.QuietUpdates";
    const int CodeLoadLimit = 6;

    public static void Run()
    {
        SessionState.SetInt(CodeLoads, 1);
        WatchUpdates();
    }

    [InitializeOnLoadMethod]
    static void ContinueAfterReload()
    {
        var loads = SessionState.GetInt(CodeLoads, 0);
        if (loads == 0)
            return;
        SessionState.SetInt(CodeLoads, loads + 1);
        WatchUpdates();
    }

    static void WatchUpdates()
    {
        SessionState.SetInt(QuietUpdates, 0);
        EditorApplication.update -= FinishAfterQuietUpdates;
        EditorApplication.update += FinishAfterQuietUpdates;
    }

    static void FinishAfterQuietUpdates()
    {
        var exitCode = 0;
        try
        {
            var loads = SessionState.GetInt(CodeLoads, 0);
            if (loads > CodeLoadLimit)
                throw new InvalidOperationException($"Packages still reload code after {CodeLoadLimit} loads");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                SessionState.SetInt(QuietUpdates, 0);
                return;
            }
            if (EditorUtility.scriptCompilationFailed)
                throw new InvalidOperationException("Scripts generated during import do not compile");
            var quiet = SessionState.GetInt(QuietUpdates, 0) + 1;
            SessionState.SetInt(QuietUpdates, quiet);
            if (quiet < 2)
                return;
            CheckPackages();
            Debug.Log($"Editor settled after {loads} code loads");
            Debug.Log("Consumer imports verified");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            exitCode = 1;
        }
        EditorApplication.update -= FinishAfterQuietUpdates;
        SessionState.EraseInt(CodeLoads);
        EditorApplication.Exit(exitCode);
    }

    static void CheckPackages()
    {
        var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
        foreach (var name in File.ReadAllLines(Path.Combine(Application.dataPath, "../expected-packages.txt")))
        {
            var package = packages.SingleOrDefault(p => p.name == name);
            if (package == null || package.source != PackageSource.Git)
                throw new InvalidOperationException("Expected an installed Git package for " + name);
            var root = "Packages/" + name;
            var guids = AssetDatabase.FindAssets("t:AssemblyDefinitionAsset", new[] { root });
            if (guids.Length == 0)
                throw new InvalidOperationException("No assembly definition imported from " + root);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith(root + "/", StringComparison.Ordinal) ||
                    !File.ReadLines(Path.Combine(package.resolvedPath, path.Substring(root.Length + 1)) + ".meta").Contains("guid: " + guid))
                    throw new InvalidOperationException($"Check the committed GUID for {path} in {name}");
            }
            Debug.Log($"{name} imported with {guids.Length} assembly definitions");
        }
    }
}
