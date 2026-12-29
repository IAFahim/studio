using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Py.Timeline;
using Studio.AnimationLab.Editor;
using Studio.MotionMatching.Editor;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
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
        public string TimelineScene;
        public Action BuildTimeline;
        public Action OpenTimeline;
        public string SampleScene;
        public string PreviousScene;
    }

    public static class StudioDemos
    {
        const string BuildAfterReloadKey = "Studio.BuildDemosAfterReload";
        const string MoreDemosLibrary = "more demos";
        const string PreviousReactions = "Assets/ReactionsDemo/ReactionsDemoUAL.unity";

        internal static bool BuildPending => SessionState.GetBool(BuildAfterReloadKey, false);

        internal sealed class SetupReport
        {
            public readonly List<string> Actions = new List<string>();
            public readonly List<string> Failures = new List<string>();

            public void Add(string message, bool failed = false)
            {
                (failed ? Failures : Actions).Add(message);
                Report(message);
            }
        }

        public static List<StudioDemo> All(StudioSettings settings)
        {
            var demos = new List<StudioDemo>();
            var builderTypes = new HashSet<Type>(MenuItems().Where(item => RunsInSetUp(settings, item.Key)).Select(item => item.Value.DeclaringType));
            foreach (var package in LibraryPackages())
                foreach (var sample in Sample.FindByPackage(package.name, null))
                {
                    if (settings.SamplesNotImported.Contains(Key(package.name, sample.displayName))) continue;
                    var imported = ImportedFolders(sample).FirstOrDefault();
                    var folder = imported == null ? null : AssetFolder(imported);
                    var scenes = folder == null ? new List<string>() : DemoScenes(new[] { folder });
                    bool stage = package.name == "com.sa.unity" && sample.displayName == "Showcase and Crowd"
                        && scenes.Count == 1 && scenes[0] == folder + "/Showcase.unity" && File.Exists(AnimationStageBuilder.Scene);
                    if (stage) scenes[0] = AnimationStageBuilder.Scene;
                    demos.Add(new StudioDemo
                    {
                        Library = LibraryOf(package),
                        Package = package.name,
                        Title = sample.displayName,
                        SampleScene = stage ? folder + "/Showcase.unity" : null,
                        Description = stage ? "Animate a crowd, blend and layer motion, drag a target, plant feet on a step and reshape a moving character." : sample.description,
                        Imported = folder != null,
                        HasBuilder = folder != null && HasBuilderIn(folder, builderTypes),
                        Folder = folder,
                        Scenes = scenes,
                        Readme = Readme(imported ?? sample.resolvedPath),
                    });
                }

            foreach (var timeline in Timelines())
            {
                var folder = Path.GetDirectoryName(timeline.stage).Replace('\\', '/');
                var demo = new StudioDemo
                {
                    Library = "py",
                    Title = ObjectNames.NicifyVariableName(Path.GetFileName(folder)),
                    Description = "Scrub a physics Timeline in Scene view without entering Play mode.",
                    Imported = true,
                    HasBuilder = true,
                    Folder = folder,
                    Readme = Readme(Path.GetFullPath(folder)),
                    TimelineScene = timeline.stage,
                    BuildTimeline = timeline.build,
                    OpenTimeline = timeline.open
                };
                if (timeline.exists) demo.Scenes.Add(timeline.stage);
                demos.Add(demo);
            }
            var reactions = demos.FirstOrDefault(demo => demo.Package == "com.sa.unity.reactions"
                && demo.Title == "Reactions Demo" && demo.Imported);
            foreach (var demo in DemosOutsideSamples())
            {
                if (reactions != null && demo.Scenes.Remove(PreviousReactions))
                {
                    if (reactions.Scenes.Count == 0) reactions.Scenes.Add(PreviousReactions);
                    else if (reactions.Scenes.Any(path => path.EndsWith("/ReactionsDemoUAL.unity", StringComparison.Ordinal)))
                        reactions.PreviousScene = PreviousReactions;
                    else demo.Scenes.Add(PreviousReactions);
                }
                if (demo.Scenes.Count > 0) demos.Add(demo);
            }
            return demos;
        }

        internal static IEnumerable<(string stage, string actors, bool exists, Action build, Action open)> Timelines()
        {
            yield return (PyTimelineDemo.Stage, PyTimelineDemo.Actors, PyTimelineDemo.IsBuilt, PyTimelineDemo.BuildMissing, PyTimelineDemo.Open);
            yield return (PyJointDemo.Stage, PyJointDemo.Actors, PyJointDemo.IsBuilt, PyJointDemo.BuildMissing, PyJointDemo.Open);
            yield return (PyDriveDemo.Stage, PyDriveDemo.Actors, PyDriveDemo.IsBuilt, PyDriveDemo.BuildMissing, PyDriveDemo.Open);
            yield return (PyRunnerDemo.Stage, PyRunnerDemo.Actors, PyRunnerDemo.IsBuilt, PyRunnerDemo.BuildMissing, PyRunnerDemo.Open);
            yield return (PyPostDemo.Stage, PyPostDemo.Actors, PyPostDemo.IsBuilt, PyPostDemo.BuildMissing, PyPostDemo.Open);
        }

        public static void SetUpAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var result = new SetupReport();
            if (ImportAll(result) > 0)
            {
                SessionState.SetBool(BuildAfterReloadKey, true);
                StudioWindow.ShowSetupResult(result.Actions, result.Failures);
                UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
                return;
            }

            BuildAll(result);
            StudioWindow.ShowSetupResult(result.Actions, result.Failures);
        }

        public static void ConfirmCompilation()
        {
            if (EditorUtility.scriptCompilationFailed)
                throw new InvalidOperationException("Studio scripts failed to compile.");
            if (Tl.Unity.Editor.TlMenuStubFiles.Sync())
                Debug.Log("STUDIO_COMPILE Generated Timeline menu scripts.");
            Debug.Log("STUDIO_COMPILE Loaded the Studio Editor assembly in Unity " + Application.unityVersion);
        }

        public static void ImportAllThenQuit()
        {
            var result = new SetupReport();
            ImportAll(result);
            Report("Completed import with " + result.Failures.Count + " failures.");
            EditorApplication.Exit(result.Failures.Count == 0 ? 0 : 1);
        }

        public static void BuildAllThenQuit()
        {
            var failures = BuildAll().Count;
            if (failures == 0)
                Tl.Unity.Editor.TlMenuStubFiles.Sync();
            Report("Completed build with " + failures + " failures.");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        static IEnumerable<string> ImportedFolders(Sample sample)
        {
            var copy = Path.GetFullPath(sample.importPath);
            if (Directory.Exists(copy)) yield return copy;

            var version = Path.GetDirectoryName(copy);
            var package = Path.GetDirectoryName(version);
            if (!Directory.Exists(package)) yield break;
            foreach (var otherVersion in Directory.EnumerateDirectories(package))
            {
                if (otherVersion == version) continue;
                var previous = Path.Combine(otherVersion, Path.GetFileName(copy));
                if (Directory.Exists(previous)) yield return previous;
            }
        }

        public static int ImportAll() => ImportAll(new SetupReport());

        static int ImportAll(SetupReport result)
        {
            var imported = 0;
            foreach (var sample in EligibleSamples(StudioSettings.LoadOrCreate()))
            {
                if (sample.isImported || ImportedFolders(sample).Any())
                {
                    if (RefreshAnimationControls(sample, result)) imported++;
                    continue;
                }
                if (ImportSample(sample, Sample.ImportOptions.HideImportWindow, result)) imported++;
            }

            AssetDatabase.Refresh();
            return imported;
        }

        static bool RefreshAnimationControls(Sample sample, SetupReport result)
        {
            var file = sample.displayName switch
            {
                "Reactions Demo" => "ReactionsDemo.cs",
                "Clip Switcher" => "Scripts/ClipSwitcherPanel.cs",
                _ => null
            };
            if (file == null) return false;
            var source = Path.Combine(sample.resolvedPath, file);
            var folder = ImportedFolders(sample).FirstOrDefault();
            if (folder == null || !File.Exists(source)) return false;
            var imported = Path.Combine(folder, file);
            if (!File.Exists(imported)) return false;
            var existing = File.ReadAllText(imported).Replace("\r\n", "\n");
            var updated = File.ReadAllText(source).Replace("\r\n", "\n");
            if (existing == updated) return false;
            using var digest = SHA256.Create();
            string hash = BitConverter.ToString(digest.ComputeHash(Encoding.UTF8.GetBytes(existing))).Replace("-", "").ToLowerInvariant();
            var original = file == "ReactionsDemo.cs"
                ? hash is "135f42a4ecc8874e0bdfdc0b0f4c1d91ac5224bb9a8efb7b7f2d571d885eac35" or "25989044309f6016301e4dbc12e57eb6942783c59a5ea848fd73cf11a3f7e54d"
                : hash == "cab7a23d4e5125ad1663fca484106dc65f11564f2045e2144095b13027398e3e";
            if (!original)
            {
                result.Add("Kept local edits in " + sample.displayName + ". Compare " + file + " with the package for the latest controls.");
                return false;
            }
            File.Copy(source, imported, true);
            result.Add("Updated the unmodified " + sample.displayName + " controls. Kept the scene and settings.");
            return true;
        }

        public static bool Import(string package, string title)
        {
            var result = new SetupReport();
            foreach (var sample in Sample.FindByPackage(package, null))
                if (sample.displayName == title)
                {
                    if (sample.isImported || ImportedFolders(sample).Any()) return true;
                    var imported = ImportSample(sample, Sample.ImportOptions.HideImportWindow, result);
                    StudioWindow.ShowSetupResult(result.Actions, result.Failures);
                    return imported;
                }

            result.Add("Could not import " + title + ". The package sample was not found.", true);
            StudioWindow.ShowSetupResult(result.Actions, result.Failures);
            return false;
        }

        internal static void ResetSample(string package, string title)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var sample in Sample.FindByPackage(package, null))
            {
                if (sample.displayName != title) continue;
                var folders = ImportedFolders(sample).Select(AssetFolder).ToArray();
                if (folders.Length == 0) return;
                if (!EditorUtility.DisplayDialog("Reset Sample",
                    "Replace the imported " + title + " sample with the package version? Changes in these imported sample folders will be lost. Duplicate the sample first to keep them.\n\n" + string.Join("\n", folders),
                    "Replace Imported Sample", "Cancel")) return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

                var result = new SetupReport();
                ImportSample(sample, Sample.ImportOptions.HideImportWindow | Sample.ImportOptions.OverridePreviousImports, result);
                StudioWindow.ShowSetupResult(result.Actions, result.Failures);
                return;
            }
        }

        static bool ImportSample(Sample sample, Sample.ImportOptions options, SetupReport result)
        {
            try
            {
                if (sample.Import(options))
                {
                    result.Add("Imported " + sample.displayName + ".");
                    return true;
                }

                result.Add("Could not import " + sample.displayName + ".", true);
            }
            catch (Exception error)
            {
                result.Add("Could not import " + sample.displayName + ". " + error.Message, true);
            }

            return false;
        }

        public static List<string> BuildAll()
        {
            var result = new SetupReport();
            BuildAll(result);
            return result.Failures;
        }

        static void BuildAll(SetupReport result)
        {
            var settings = StudioSettings.LoadOrCreate();
            var menuItems = MenuItems();
            var builders = SampleBuilders(settings, menuItems, result).Distinct().ToList();
            ReimportSampleScreens(settings);
            foreach (var builder in builders)
                RunBuilder(menuItems, builder.menu, builder.menu, result, builder.scene);

            try
            {
                StudioCrowdMesh.Prepare(All(settings));
            }
            catch (Exception error)
            {
                result.Add("Could not prepare the Showcase crowd. " + error.Message, true);
            }

            foreach (var menu in settings.MoreBuilders.Distinct())
            {
                var title = menu.Substring(menu.LastIndexOf('/') + 1);
                if (title.StartsWith("Build ", StringComparison.Ordinal)) title = title.Substring(6);
                if (!menuItems.ContainsKey(menu))
                {
                    result.Add("Could not build " + title + ". The menu ‘" + menu + "’ was not found. Check Studio > Settings > More Builders.", true);
                    continue;
                }

                var outputs = BuilderOutputs(menu);
                if (outputs.Length == 0)
                    result.Add("To build " + title + ", use ‘" + menu + "’ in Unity.");
                else
                {
                    var missing = outputs.Where(path => !File.Exists(path)).ToArray();
                    if (missing.Length == 0)
                        result.Add("Kept the existing " + title + ".");
                    else if (missing.Length == outputs.Length)
                        RunBuilder(menuItems, menu, title, result);
                    else
                        result.Add("Could not build " + title + ". Missing: " + string.Join(", ", missing) +
                            ". Kept the existing files. Open that playground to check its saved assets.", true);
                }
            }

            if (StudioMotionMatchingBuilder.IsBuilt)
                result.Add("Kept the existing Motion Matching Demo.");
            else
                try
                {
                    StudioMotionMatchingBuilder.BuildMissing();
                    result.Add("Built Motion Matching Demo.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Motion Matching Demo. " + error.Message, true);
                }

            if (StudioPyDemoBuilder.IsBuilt)
                result.Add("Kept the existing Py Demo.");
            else
                try
                {
                    StudioPyDemoBuilder.BuildMissing();
                    result.Add("Built Py Demo.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Py Demo. " + error.Message, true);
                }

            if (StudioPyGrabBuilder.IsBuilt)
                result.Add("Kept the existing Py Grab Demo.");
            else
                try
                {
                    StudioPyGrabBuilder.BuildMissing();
                    result.Add("Built Py Grab Demo.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Py Grab Demo. " + error.Message, true);
                }

            if (StudioStuntDummiesBuilder.IsBuilt)
                result.Add("Kept the existing Stunt Dummies.");
            else
                try
                {
                    StudioStuntDummiesBuilder.BuildMissing();
                    result.Add("Built Stunt Dummies.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Stunt Dummies. " + error.Message, true);
                }

            if (StudioTimeLabBuilder.IsBuilt)
                result.Add("Kept the existing Time Lab.");
            else
                try
                {
                    StudioTimeLabBuilder.BuildMissing();
                    result.Add("Built Time Lab.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Time Lab. " + error.Message, true);
                }

            if (StudioPinballBuilder.IsBuilt)
                result.Add("Kept the existing Pinball.");
            else
                try
                {
                    StudioPinballBuilder.BuildMissing();
                    result.Add("Built Pinball.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Pinball. " + error.Message, true);
                }

            if (StudioStampedeBuilder.IsBuilt)
                result.Add("Kept the existing Stampede.");
            else
                try
                {
                    StudioStampedeBuilder.BuildMissing();
                    result.Add("Built Stampede.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Stampede. " + error.Message, true);
                }

            if (StudioSmashYardBuilder.IsBuilt)
                result.Add("Kept the existing Smash Yard.");
            else
                try
                {
                    StudioSmashYardBuilder.BuildMissing();
                    result.Add("Built Smash Yard.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Smash Yard. " + error.Message, true);
                }

            if (StudioParcelFactoryBuilder.IsBuilt)
                result.Add("Kept the existing Parcel Factory.");
            else
                try
                {
                    StudioParcelFactoryBuilder.BuildMissing();
                    result.Add("Built Parcel Factory.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Parcel Factory. " + error.Message, true);
                }

            if (StudioRaftRapidsBuilder.IsBuilt)
                result.Add("Kept the existing Raft Rapids.");
            else
                try
                {
                    StudioRaftRapidsBuilder.BuildMissing();
                    result.Add("Built Raft Rapids.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Raft Rapids. " + error.Message, true);
                }

            if (StudioPipsIslandBuilder.IsBuilt)
                result.Add("Kept the existing Pip's Island.");
            else
                try
                {
                    StudioPipsIslandBuilder.BuildMissing();
                    result.Add("Built Pip's Island.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Pip's Island. " + error.Message, true);
                }

            try
            {
                bool existing = StudioLaggyRaceBuilder.IsBuilt;
                StudioLaggyRaceBuilder.BuildMissing();
                result.Add(existing ? "Kept the existing Laggy Race." : "Built Laggy Race.");
            }
            catch (Exception error)
            {
                result.Add("Could not build Laggy Race. " + error.Message, true);
            }

            if (StudioPySurfacesBuilder.IsBuilt)
                result.Add("Kept the existing Py Surfaces Demo.");
            else
                try
                {
                    StudioPySurfacesBuilder.BuildMissing();
                    result.Add("Built Py Surfaces Demo.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Py Surfaces Demo. " + error.Message, true);
                }

            if (StudioInputLabBuilder.IsBuilt)
                result.Add("Kept the existing Input Lab.");
            else
                try
                {
                    StudioInputLabBuilder.BuildMissing();
                    result.Add("Built Input Lab.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Input Lab. " + error.Message, true);
                }

            foreach (var timeline in Timelines())
                BuildPhysicsTimeline(Path.GetFileNameWithoutExtension(timeline.stage), timeline.exists, timeline.build, result);

            if (StudioShowcaseBuilder.IsBuilt)
                result.Add("Kept the existing Studio Showcase.");
            else
                try
                {
                    StudioShowcaseBuilder.BuildMissing();
                    result.Add("Built Studio Showcase.");
                }
                catch (Exception error)
                {
                    result.Add("Could not build Studio Showcase. " + error.Message, true);
                }

            AssetDatabase.SaveAssets();
        }

        static void BuildPhysicsTimeline(string name, bool exists, Action build, SetupReport result)
        {
            if (exists)
            {
                result.Add("Kept the existing " + name + ".");
                return;
            }
            try
            {
                build();
                result.Add("Built " + name + ".");
            }
            catch (Exception error)
            {
                result.Add("Could not build " + name + ". " + error.Message, true);
            }
        }

        internal static void RunBuilder(Dictionary<string, MethodInfo> menuItems, string menu, string title, SetupReport result,
            string scene = null)
        {
            try
            {
                menuItems[menu].Invoke(null, null);
                if (scene != null && !AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                {
                    result.Add("Could not build " + title + ". Expected " + scene + ". Check the Console for missing sample dependencies.", true);
                    return;
                }
                result.Add("Built " + title + ".");
            }
            catch (TargetInvocationException error)
            {
                result.Add("Could not build " + title + ". " + (error.InnerException ?? error).Message, true);
            }
        }

        internal static string[] BuilderOutputs(string menu)
        {
            switch (menu)
            {
                case "Bond/Build Playground Scene":
                    return new[] { "Assets/BondPlayground/BondPlayground.unity", "Assets/BondPlayground/BondShowcaseTimeline.playable" };
                case StudioShowcaseBuilder.SvBuildMenu:
                    const string scene = "Assets/BondSvPlayground/BondSvPlayground.unity";
                    const string words = "Assets/BondSvPlaygroundWords/BondSvPlaygroundWords.unity";
                    var needleComponent = Type.GetType("Bond.Unity.SvLego.BondSvLegoNeedle, Bond.Unity.SvLego.Needle");
                    var needleSettings = Type.GetType("Bond.Unity.SvLego.BondSvNeedleSettings, Bond.Unity.SvLego.Needle");
                    return needleComponent != null && needleSettings != null
                        ? new[] { scene, words } : new[] { scene };
                case StudioSettings.ElementsBuilder:
                    return new[] { "Assets/BondElements/ElementsPlayground.unity" };
                case StudioSettings.TimelineUnitBuilder:
                    return new[]
                    {
                        "Assets/BondTimelineUnit/Bond Timeline Unit.unity",
                        "Assets/BondTimelineUnit/Bond Timeline Unit Objects.unity",
                        "Assets/BondTimelineUnit/Bond Timeline Unit World.asset",
                        "Assets/BondTimelineUnit/Retreat.playable",
                        "Assets/BondTimelineUnit/Return.playable",
                        "Assets/BondTimelineUnit/Beast.mat",
                    };
                case StudioShowcaseBuilder.InfluenceBuildMenu:
                    return new[]
                    {
                        "Assets/BondInfluencePlayground/Influence Playground.unity",
                        StudioShowcaseBuilder.InfluenceObjectsPath,
                        "Assets/BondInfluencePlayground/World/Leader Pull.asset",
                        "Assets/BondInfluencePlayground/World/Footprint.asset",
                    };
                default:
                    return Array.Empty<string>();
            }
        }

        [InitializeOnLoadMethod]
        static void BuildIfImportAskedForIt()
        {
            if (!SessionState.GetBool(BuildAfterReloadKey, false)) return;
            SessionState.EraseBool(BuildAfterReloadKey);
            EditorApplication.delayCall += () =>
            {
                var result = new SetupReport();
                if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    BuildAll(result);
                StudioWindow.ShowSetupResult(result.Actions, result.Failures, true);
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
            foreach (var sample in EligibleSamples(settings))
                foreach (var folder in ImportedFolders(sample))
                    yield return AssetFolder(folder);
        }

        static IEnumerable<Sample> EligibleSamples(StudioSettings settings) =>
            LibraryPackages().SelectMany(package => Sample.FindByPackage(package.name, null)
                .Where(sample => !settings.SamplesNotImported.Contains(Key(package.name, sample.displayName))));

        static bool HasBuilderIn(string folder, HashSet<Type> builderTypes)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { folder }))
            {
                var type = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid))?.GetClass();
                if (type != null && builderTypes.Contains(type)) return true;
            }

            return false;
        }

        static IEnumerable<(string menu, string scene)> SampleBuilders(StudioSettings settings, Dictionary<string, MethodInfo> menuItems, SetupReport result)
        {
            var folders = new List<string>();
            foreach (var sample in EligibleSamples(settings))
            {
                var imported = ImportedFolders(sample).ToList();
                if (imported.Count == 0) continue;
                const string reactions = StudioSettings.UalReactionsBuilder;
                bool needsReactions = sample.displayName == "Reactions Demo" && RunsInSetUp(settings, reactions);
                string scene = AssetFolder(imported[0]) + "/ReactionsDemoUAL.unity";
                if (imported.Any(folder => HasLocalAssets(sample.resolvedPath, folder)))
                {
                    if (needsReactions && !AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                    {
                        result.Add("Could not build Reactions Demo. Kept local assets in " + AssetFolder(imported[0])
                            + ". Back up your edits before using Reset Sample to restore missing files.", true);
                        continue;
                    }
                    result.Add("Kept the existing " + sample.displayName + " assets.");
                    const string control = "Tl/Samples/Build Control Demo";
                    if (sample.displayName == "Force demo" && imported.Count == 1 &&
                        menuItems.ContainsKey(control) && RunsInSetUp(settings, control) &&
                        MissingControlDemo(imported[0]))
                        yield return (control, null);
                }
                else if (needsReactions)
                {
                    var script = AssetFolder(imported[0]) + "/Editor/ReactionsDemoBuilder.cs";
                    if (imported.Count != 1 || !menuItems.TryGetValue(reactions, out var method)
                        || AssetDatabase.LoadAssetAtPath<MonoScript>(script)?.GetClass() != method.DeclaringType)
                        result.Add("Could not build Reactions Demo. Expected one imported sample with the menu " + reactions + ".", true);
                    else
                        yield return (reactions, scene);
                }
                else
                    folders.AddRange(imported.Select(AssetFolder));
            }
            if (folders.Count == 0) yield break;
            var typesInSamples = new HashSet<Type>();
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", folders.ToArray()))
            {
                var type = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid))?.GetClass();
                if (type != null) typesInSamples.Add(type);
            }

            foreach (var item in menuItems)
                if (typesInSamples.Contains(item.Value.DeclaringType) && RunsInSetUp(settings, item.Key))
                    yield return (item.Key, null);
        }

        static bool RunsInSetUp(StudioSettings settings, string menu)
        {
            var name = menu.Substring(menu.LastIndexOf('/') + 1);
            return name.StartsWith("Build ", StringComparison.Ordinal) && !settings.MenuItemsNeverRun.Contains(menu);
        }

        static bool MissingControlDemo(string folder)
        {
            var builders = AssetDatabase.FindAssets("ForceDemoBuilder t:MonoScript")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => Path.GetFileName(path) == "ForceDemoBuilder.cs").ToArray();
            if (builders.Length != 1 || builders[0] != AssetFolder(folder).TrimEnd('/') + "/Editor/ForceDemoBuilder.cs")
                return false;

            string scenes = Path.Combine(folder, "Scenes");
            return File.Exists(Path.Combine(scenes, "Force Demo.unity")) &&
                !new[] { "Control Demo.unity", "Control Demo Objects.unity", "Control Demo Objects.mat",
                    "Dash.playable", "Push Then Dash.playable" }.Any(name => File.Exists(Path.Combine(scenes, name)));
        }

        static bool EditorPath(string path) =>
            ("/" + path.Replace('\\', '/')).IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0;

        internal static bool HasLocalAssets(string source, string folder)
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)
                    || file.EndsWith(".gen.csproj", StringComparison.OrdinalIgnoreCase)
                    || file.EndsWith(".gen.props", StringComparison.OrdinalIgnoreCase)) continue;
                var relative = Path.GetRelativePath(folder, file);
                var packageFile = Path.Combine(source, relative);
                if (!File.Exists(packageFile)) return true;
                if (file.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                    && (!EditorPath(relative) || !File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(packageFile))))
                    return true;
            }
            return false;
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

        [Serializable]
        sealed class Manifest
        {
            public string[] testables = Array.Empty<string>();
        }

        static IEnumerable<PackageInfo> LibraryPackages()
        {
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText("Packages/manifest.json"));
            var order = manifest.testables ?? Array.Empty<string>();
            return PackageInfo.GetAllRegisteredPackages()
                .Where(package => LibraryOf(package) != null)
                .OrderBy(package =>
                {
                    int index = Array.IndexOf(order, package.name);
                    return index < 0 ? int.MaxValue : index;
                })
                .ThenBy(package => package.name, StringComparer.Ordinal);
        }

        static string LibraryOf(PackageInfo package)
        {
            var libs = Path.GetFullPath("libs") + Path.DirectorySeparatorChar;
            var path = Path.GetFullPath(package.resolvedPath);
            if (!path.StartsWith(libs, StringComparison.Ordinal))
                return File.Exists(Path.Combine(path, "studio-demos.json")) ? package.name : null;
            return path.Substring(libs.Length).Split(Path.DirectorySeparatorChar)[0];
        }

        static IEnumerable<StudioDemo> DemosOutsideSamples()
        {
            var timelines = Timelines().ToLookup(t => Path.GetDirectoryName(t.stage).Replace('\\', '/'));
            foreach (var folder in AssetDatabase.GetSubFolders("Assets"))
            {
                if (folder == "Assets/Samples" || folder == "Assets/Studio" || folder == StudioShowcaseBuilder.Folder) continue;
                var scenes = DemoScenes(new[] { folder });
                foreach (var timeline in timelines[folder])
                {
                    scenes.Remove(timeline.stage);
                    scenes.Remove(timeline.actors);
                }
                scenes.Remove("Assets/Phone/Launcher.unity");
                if (scenes.Count == 0) continue;
                var physicsFolder = timelines.Contains(folder);
                var readme = Readme(Path.GetFullPath(folder));
                yield return new StudioDemo
                {
                    Library = physicsFolder || folder == StudioPyDemoBuilder.Folder || folder == StudioTimeLabBuilder.Folder || folder == StudioStuntDummiesBuilder.Folder || folder == StudioParcelFactoryBuilder.Folder || folder == StudioPinballBuilder.Folder || folder == StudioStampedeBuilder.Folder || folder == StudioSmashYardBuilder.Folder || folder == StudioLaggyRaceBuilder.Folder || folder == StudioPipsIslandBuilder.Folder || folder == StudioRaftRapidsBuilder.Folder || folder == StudioPyGrabBuilder.Folder || folder == StudioPySurfacesBuilder.Folder ? "py" :
                        folder == StudioInputLabBuilder.Folder ? "inp" : MoreDemosLibrary,
                    Title = physicsFolder && scenes.Count == 1 ? Path.GetFileNameWithoutExtension(scenes[0]) :
                        ObjectNames.NicifyVariableName(Path.GetFileName(folder)),
                    Description = readme == null ? "" : FirstParagraph(readme),
                    Imported = true,
                    Scenes = scenes,
                    Readme = readme,
                };
            }
        }

        internal static List<string> DemoScenes(string[] folders)
        {
            var scenes = AssetDatabase.FindAssets("t:SceneAsset", folders).Select(AssetDatabase.GUIDToAssetPath)
                .Where(scene => !EditorPath(scene)).Distinct().ToList();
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
