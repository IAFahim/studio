using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Studio.Editor
{
    public sealed class StudioDemo
    {
        public string Library;
        public string Package;
        public string Title;
        public string Description;
        public bool Imported;
        public bool HasBuilder;
        public string Folder;
        public List<string> Scenes = new List<string>();
        public string Readme;
    }

    public static class StudioDemos
    {
        const string BuildAfterReloadKey = "Studio.BuildDemosAfterReload";
        const string MoreDemosLibrary = "more demos";

        public static List<StudioDemo> All(StudioSettings settings)
        {
            var demos = new List<StudioDemo>();
            var builderTypes = new HashSet<Type>(MenuItems().Where(item => !settings.MenuItemsNeverRun.Contains(item.Key)).Select(item => item.Value.DeclaringType));
            foreach (var package in LibraryPackages())
                foreach (var sample in Sample.FindByPackage(package.name, null))
                {
                    if (settings.SamplesNotImported.Contains(Key(package.name, sample.displayName))) continue;
                    var folder = sample.isImported ? AssetFolder(sample.importPath) : null;
                    demos.Add(new StudioDemo
                    {
                        Library = LibraryOf(package),
                        Package = package.name,
                        Title = sample.displayName,
                        Description = sample.description,
                        Imported = sample.isImported,
                        HasBuilder = folder != null && HasBuilderIn(folder, builderTypes),
                        Folder = folder,
                        Scenes = folder == null ? new List<string>() : DemoScenes(new[] { folder }),
                        Readme = Readme(sample.isImported ? Path.GetFullPath(sample.importPath) : sample.resolvedPath),
                    });
                }

            demos.AddRange(DemosOutsideSamples());
            return demos;
        }

        public static void SetUpAll()
        {
            if (ImportAll() > 0)
            {
                SessionState.SetBool(BuildAfterReloadKey, true);
                UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
                return;
            }

            BuildAll();
        }

        public static void ImportAllThenQuit()
        {
            ImportAll();
            EditorApplication.Exit(0);
        }

        public static void BuildAllThenQuit()
        {
            EditorApplication.Exit(BuildAll().Count == 0 ? 0 : 1);
        }

        static bool DiffersFromItsLibrary(Sample sample)
        {
            var library = sample.resolvedPath;
            var copy = Path.GetFullPath(sample.importPath);
            if (!Directory.Exists(library) || !Directory.Exists(copy))
                return false;
            var libraryFiles = Directory.GetFiles(library, "*", SearchOption.AllDirectories)
                .Where(file => !file.EndsWith(".meta", StringComparison.Ordinal))
                .Select(file => Path.GetRelativePath(library, file))
                .ToList();
            foreach (var file in libraryFiles)
            {
                var copied = Path.Combine(copy, file);
                if (!File.Exists(copied) || !File.ReadAllBytes(copied).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(library, file))))
                    return true;
            }
            var libraryScripts = new HashSet<string>(libraryFiles);
            return Directory.GetFiles(copy, "*.cs", SearchOption.AllDirectories).Any(file => !libraryScripts.Contains(Path.GetRelativePath(copy, file)));
        }

        public static int ImportAll()
        {
            var settings = StudioSettings.LoadOrCreate();
            var imported = 0;
            foreach (var package in LibraryPackages())
                foreach (var sample in Sample.FindByPackage(package.name, null))
                {
                    var key = Key(package.name, sample.displayName);
                    if (settings.SamplesNotImported.Contains(key)) continue;
                    var changedInItsLibrary = sample.isImported && DiffersFromItsLibrary(sample);
                    if (sample.isImported && !changedInItsLibrary) continue;
                    if (sample.Import(Sample.ImportOptions.HideImportWindow | Sample.ImportOptions.OverridePreviousImports))
                    {
                        imported++;
                        Report((changedInItsLibrary ? "refreshed " : "imported ") + key);
                    }
                    else
                    {
                        Report("could not import " + key);
                    }
                }

            AssetDatabase.Refresh();
            return imported;
        }

        public static bool Import(string package, string title)
        {
            foreach (var sample in Sample.FindByPackage(package, null))
                if (sample.displayName == title && sample.Import(Sample.ImportOptions.HideImportWindow))
                {
                    AssetDatabase.Refresh();
                    return true;
                }

            return false;
        }

        public static List<string> BuildAll()
        {
            var settings = StudioSettings.LoadOrCreate();
            var menuItems = MenuItems();
            var builders = SampleBuilders(settings, menuItems).ToList();
            foreach (var menu in settings.MoreBuilders)
                builders.Add(menu);

            ReimportSampleScreens(settings);
            var failed = new List<string>();
            foreach (var menu in builders.Distinct())
            {
                if (!menuItems.TryGetValue(menu, out var method))
                {
                    failed.Add(menu + ": no such menu item");
                    Report("missing " + menu);
                    continue;
                }

                try
                {
                    method.Invoke(null, null);
                    Report("built " + menu);
                }
                catch (TargetInvocationException error)
                {
                    failed.Add(menu + ": " + error.InnerException?.Message);
                    Report("failed " + menu + ": " + error.InnerException?.Message);
                }
            }

            try
            {
                StudioShowcaseBuilder.Build();
                Report("built " + StudioShowcaseBuilder.BuildMenu);
            }
            catch (Exception error)
            {
                failed.Add(StudioShowcaseBuilder.BuildMenu + ": " + error.Message);
                Report("failed " + StudioShowcaseBuilder.BuildMenu + ": " + error.Message);
            }

            AssetDatabase.SaveAssets();
            return failed;
        }

        [InitializeOnLoadMethod]
        static void BuildIfImportAskedForIt()
        {
            if (!SessionState.GetBool(BuildAfterReloadKey, false)) return;
            SessionState.EraseBool(BuildAfterReloadKey);
            EditorApplication.delayCall += () =>
            {
                BuildAll();
                if (EditorWindow.HasOpenInstances<StudioWindow>()) EditorWindow.GetWindow<StudioWindow>().Rebuild();
            };
        }

        static void ReimportSampleScreens(StudioSettings settings)
        {
            var folders = ImportedSampleFolders(settings).ToArray();
            if (folders.Length == 0) return;
            foreach (var guid in AssetDatabase.FindAssets("t:VisualTreeAsset", folders))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }

        static IEnumerable<string> ImportedSampleFolders(StudioSettings settings)
        {
            foreach (var package in LibraryPackages())
                foreach (var sample in Sample.FindByPackage(package.name, null))
                    if (sample.isImported && !settings.SamplesNotImported.Contains(Key(package.name, sample.displayName)))
                        yield return AssetFolder(sample.importPath);
        }

        static bool HasBuilderIn(string folder, HashSet<Type> builderTypes)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { folder }))
            {
                var type = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid))?.GetClass();
                if (type != null && builderTypes.Contains(type)) return true;
            }

            return false;
        }

        static IEnumerable<string> SampleBuilders(StudioSettings settings, Dictionary<string, MethodInfo> menuItems)
        {
            var folders = ImportedSampleFolders(settings).ToList();
            if (folders.Count == 0) yield break;
            var typesInSamples = new HashSet<Type>();
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", folders.ToArray()))
            {
                var type = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid))?.GetClass();
                if (type != null) typesInSamples.Add(type);
            }

            foreach (var item in menuItems)
                if (typesInSamples.Contains(item.Value.DeclaringType) && !settings.MenuItemsNeverRun.Contains(item.Key))
                    yield return item.Key;
        }

        static Dictionary<string, MethodInfo> MenuItems()
        {
            var menuItems = new Dictionary<string, MethodInfo>();
            foreach (var method in TypeCache.GetMethodsWithAttribute<MenuItem>())
                foreach (MenuItem item in method.GetCustomAttributes(typeof(MenuItem), false))
                    if (!item.validate && method.GetParameters().Length == 0 && !menuItems.ContainsKey(item.menuItem))
                        menuItems.Add(item.menuItem, method);
            return menuItems;
        }

        static IEnumerable<PackageInfo> LibraryPackages()
        {
            var manifest = File.ReadAllText("Packages/manifest.json");
            return PackageInfo.GetAllRegisteredPackages()
                .Where(package => LibraryOf(package) != null)
                .OrderBy(package => manifest.IndexOf("\"" + package.name + "\"", StringComparison.Ordinal));
        }

        static string LibraryOf(PackageInfo package)
        {
            var libs = Path.GetFullPath("libs") + Path.DirectorySeparatorChar;
            var path = Path.GetFullPath(package.resolvedPath);
            if (!path.StartsWith(libs, StringComparison.Ordinal)) return null;
            return path.Substring(libs.Length).Split(Path.DirectorySeparatorChar)[0];
        }

        static IEnumerable<StudioDemo> DemosOutsideSamples()
        {
            foreach (var folder in AssetDatabase.GetSubFolders("Assets"))
            {
                if (folder == "Assets/Samples" || folder == "Assets/Studio" || folder == StudioShowcaseBuilder.Folder) continue;
                var scenes = DemoScenes(new[] { folder });
                if (scenes.Count == 0) continue;
                var readme = Readme(Path.GetFullPath(folder));
                yield return new StudioDemo
                {
                    Library = MoreDemosLibrary,
                    Title = ObjectNames.NicifyVariableName(Path.GetFileName(folder)),
                    Description = readme == null ? "" : FirstParagraph(readme),
                    Imported = true,
                    Scenes = scenes,
                    Readme = readme,
                };
            }
        }

        static List<string> DemoScenes(string[] folders)
        {
            var scenes = AssetDatabase.FindAssets("t:SceneAsset", folders).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            var subScenes = new HashSet<string>(scenes.SelectMany(scene => AssetDatabase.GetDependencies(scene, false).Where(dependency => dependency != scene)));
            return scenes.Where(scene => !subScenes.Contains(scene)).OrderBy(scene => scene, StringComparer.Ordinal).ToList();
        }

        static string Readme(string folder)
        {
            if (folder == null || !Directory.Exists(folder)) return null;
            foreach (var name in new[] { "README.md", "Designer Guide.md" })
            {
                var path = Path.Combine(folder, name);
                if (File.Exists(path)) return path;
            }

            return null;
        }

        static string FirstParagraph(string markdownPath)
        {
            var lines = File.ReadAllLines(markdownPath).SkipWhile(line => line.StartsWith("#") || line.Trim().Length == 0).TakeWhile(line => line.Trim().Length > 0);
            return string.Join(" ", lines);
        }

        static string AssetFolder(string fullPath)
        {
            var project = Path.GetFullPath(".") + Path.DirectorySeparatorChar;
            return Path.GetFullPath(fullPath).Substring(project.Length).Replace(Path.DirectorySeparatorChar, '/');
        }

        static string Key(string package, string sample)
        {
            return package + " / " + sample;
        }

        static void Report(string line)
        {
            Debug.Log("STUDIO_DEMO " + line);
        }
    }
}
