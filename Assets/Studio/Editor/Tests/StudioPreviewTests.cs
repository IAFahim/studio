using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Studio.Authoring;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Studio.Editor.Tests
{
    public sealed class StudioExportTests
    {
        static (string name, string[] sources, string[] references)[] Assemblies(bool player)
        {
#if STUDIO_COMPILATION_PROJECTS
            var target = player ? ProjectTarget.PlayerWithTestAssemblies : ProjectTarget.Editor;
            return CompilationPipeline.GetProjects(target)
                .Select(project => (project.name, project.sourceFileRelativePaths,
                    project.referencedProjects.Concat(project.referencePaths).ToArray())).ToArray();
#else
            var target = player ? AssembliesType.Player : AssembliesType.Editor;
            return CompilationPipeline.GetAssemblies(target)
                .Select(assembly => (assembly.name, assembly.sourceFiles, assembly.allReferences)).ToArray();
#endif
        }

        [Test]
        public void StudioJsonToolkitAndInstalledAdaptersStayOutOfPlayerAssemblies()
        {
            var excluded = JsonExportCatalog.Shared.Exporters
                .Select(writer => writer.GetType().Assembly.GetName().Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.That(excluded, Is.Not.Empty);
            excluded.Add(typeof(IJsonExport).Assembly.GetName().Name);

            var editor = Assemblies(false);
            CollectionAssert.IsSubsetOf(excluded, editor.Select(assembly => assembly.name).ToArray());
            var sources = editor.Where(assembly => excluded.Contains(assembly.name))
                .SelectMany(assembly => assembly.sources)
                .Select(path => path.Replace('\\', '/')).ToHashSet(StringComparer.Ordinal);

            var player = Assemblies(true);
            Assert.That(player, Is.Not.Empty);
            foreach (var assembly in player)
            {
                Assert.That(excluded.Contains(assembly.name), Is.False, assembly.name);
                foreach (var reference in assembly.references)
                    if (excluded.Contains(reference) || excluded.Contains(Path.GetFileNameWithoutExtension(reference)))
                        Assert.Fail($"{assembly.name} references {reference}");
                foreach (var source in assembly.sources)
                    if (sources.Contains(source.Replace('\\', '/')))
                        Assert.Fail($"{assembly.name} compiles Editor export code from {source}");
            }
        }

        [Test]
        public void InstalledStudioExportersRegisterById()
        {
            var catalog = JsonExportCatalog.Shared;
            var expected = new[]
            {
                "com.bond.unity.armed-rules",
                "com.bond.unity.elements",
                "com.bond.unity.lego-world",
                "com.bond.unity.playground",
                "com.gi.entities",
                "com.humanoid.clips",
                "com.iafahim.inp",
                "com.iafahim.py",
                "com.iafahim.py.timeline",
                "com.iafahim.py.timeline.scene",
                "com.sa.unity",
                "com.sv.columns.entities",
                "com.sv.unity.v4",
                "com.tl.unity.timeline",
            };
            CollectionAssert.IsSubsetOf(expected, catalog.Exporters.Select(writer => writer.Id).ToArray(),
                string.Join(Environment.NewLine, catalog.Issues));
            if (UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(package => package.name == "com.needle.inference"))
                Assert.That(catalog.TryGet("com.needle.inference", out _), Is.True, string.Join(Environment.NewLine, catalog.Issues));
        }
    }

    public sealed class DemoSceneTests
    {
        SceneSetup[] previous;
        string folder;
        string first, second, original, inactive;

        [SetUp]
        public void CreateDemos()
        {
            previous = null;
            folder = null;
            var initial = EditorSceneManager.GetSceneManagerSetup();
            var open = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            if (DemoScenes.HasDemo || open.Any(scene => scene.isDirty))
                Assert.Fail("Save your work and unload any Studio demo before running these scene tests.");
            if (open.Any(scene => string.IsNullOrEmpty(scene.path)) || initial.Any(scene => string.IsNullOrEmpty(scene.path)))
                Assert.IsTrue(Application.isBatchMode && open.Length == 1 && string.IsNullOrEmpty(open[0].path),
                    "Save the untitled scene before running these scene tests.");

            previous = initial;
            try
            {
                var id = AssetDatabase.CreateFolder("Assets", "DemoScenes-" + Guid.NewGuid().ToString("N"));
                folder = AssetDatabase.GUIDToAssetPath(id);
                Assert.IsTrue(folder.StartsWith("Assets/DemoScenes-", StringComparison.Ordinal));
                original = Save("Home", NewSceneMode.Single);
                first = Save("First");
                second = Save("Second");
                inactive = Save("Unloaded");
                var active = EditorSceneManager.OpenScene(Save("Active"), OpenSceneMode.Additive);
                Assert.IsTrue(SceneManager.SetActiveScene(active));
                EditorSceneManager.OpenScene(inactive, OpenSceneMode.AdditiveWithoutLoading);
            }
            catch
            {
                RestoreEditor();
                throw;
            }
        }

        string Save(string title, NewSceneMode mode = NewSceneMode.Additive)
        {
            var path = folder + "/" + title + ".unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            Assert.IsTrue(EditorSceneManager.SaveScene(scene, path), path);
            Assert.AreEqual(path, scene.path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), path);
            Assert.IsNotEmpty(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets), path);
            if (mode == NewSceneMode.Additive) Assert.IsTrue(EditorSceneManager.CloseScene(scene, true));
            return path;
        }

        [TearDown]
        public void RestoreEditor()
        {
            if (previous == null) return;
            var initial = previous;
            previous = null;
            DemoScenes.KeepCurrent(() => true);
            if (initial.Length == 0 || initial.Any(scene => string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            else
            {
                EditorSceneManager.RestoreSceneManagerSetup(initial);
                CollectionAssert.AreEqual(Describe(initial), Setup());
            }
            if (!string.IsNullOrEmpty(folder) && folder.StartsWith("Assets/DemoScenes-", StringComparison.Ordinal))
                AssetDatabase.DeleteAsset(folder);
            folder = null;
        }

        static string[] Setup() => Describe(EditorSceneManager.GetSceneManagerSetup());

        static string[] Describe(SceneSetup[] scenes) => scenes
            .Select(scene => $"{scene.path} loaded={scene.isLoaded} active={scene.isActive}").ToArray();

        string ImportedTemplate(out string source, out string imported)
        {
            source = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(folder, "Package"));
            imported = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(folder, "Imported"));
            AssetDatabase.CreateFolder(source, "Editor");
            AssetDatabase.CreateFolder(imported, "Editor");
            const string template = "/Editor/ReactionsBuildTemplate.unity";
            Assert.IsTrue(AssetDatabase.CopyAsset(first, source + template));
            Assert.IsTrue(AssetDatabase.CopyAsset(source + template, imported + template));
            CollectionAssert.AreEqual(File.ReadAllBytes(source + template), File.ReadAllBytes(imported + template));
            return imported + template;
        }

        [Test]
        public void UnmodifiedEditorTemplateAllowsSetupButOnlyTheBuiltSceneCanOpen()
        {
            ImportedTemplate(out var source, out var imported);
            Assert.IsFalse(StudioDemos.HasLocalAssets(source, imported));
            CollectionAssert.IsEmpty(StudioDemos.DemoScenes(new[] { imported }));
            var output = imported + "/ReactionsDemoUAL.unity";
            Assert.IsTrue(AssetDatabase.CopyAsset(second, output));
            Assert.IsTrue(StudioDemos.HasLocalAssets(source, imported));
            CollectionAssert.AreEqual(new[] { output }, StudioDemos.DemoScenes(new[] { imported }));
        }

        [Test]
        public void ModifiedTemplateStaysProtectedAndIsNeverListedAsAPlayableScene()
        {
            var path = ImportedTemplate(out var source, out var imported);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                SceneManager.MoveGameObjectToScene(new GameObject("Local edit"), scene);
                Assert.IsTrue(EditorSceneManager.SaveScene(scene));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
            var edit = File.ReadAllBytes(path);
            Assert.IsTrue(StudioDemos.HasLocalAssets(source, imported));
            CollectionAssert.IsEmpty(StudioDemos.DemoScenes(new[] { imported }));
            CollectionAssert.AreEqual(edit, File.ReadAllBytes(path));
        }

        [Test]
        public void ShippedScenesAndUnrecognisedEditorFilesStillBlockAutomaticRebuilds()
        {
            ImportedTemplate(out var source, out var imported);
            Assert.IsTrue(AssetDatabase.CopyAsset(first, imported + "/Editor/Extra.unity"));
            Assert.IsTrue(StudioDemos.HasLocalAssets(source, imported));
            CollectionAssert.IsEmpty(StudioDemos.DemoScenes(new[] { imported }));
            Assert.IsTrue(AssetDatabase.DeleteAsset(imported + "/Editor/Extra.unity"));
            Assert.IsTrue(AssetDatabase.CopyAsset(first, source + "/Crowd.unity"));
            Assert.IsTrue(AssetDatabase.CopyAsset(first, imported + "/Crowd.unity"));
            Assert.IsTrue(StudioDemos.HasLocalAssets(source, imported));
            CollectionAssert.AreEqual(new[] { imported + "/Crowd.unity" }, StudioDemos.DemoScenes(new[] { imported }));
        }

        [Test]
        public void AMenuThatReturnsWithoutTheRequiredOutputIsReportedAsAFailure()
        {
            var method = typeof(Directory).GetMethod(nameof(Directory.GetCurrentDirectory), Type.EmptyTypes);
            var menus = new Dictionary<string, MethodInfo> { [StudioSettings.UalReactionsBuilder] = method };
            var result = new StudioDemos.SetupReport();
            var missing = folder + "/ReactionsDemoUAL.unity";
            StudioDemos.RunBuilder(menus, StudioSettings.UalReactionsBuilder, "Reactions Demo", result, missing);
            Assert.IsEmpty(result.Actions);
            StringAssert.Contains(missing, result.Failures.Single());
            Assert.IsTrue(AssetDatabase.CopyAsset(first, missing));
            StudioDemos.RunBuilder(menus, StudioSettings.UalReactionsBuilder, "Reactions Demo", result, missing);
            Assert.AreEqual("Built Reactions Demo.", result.Actions.Single());
            Assert.AreEqual(1, result.Failures.Count);
        }

        [Test]
        public void OpenSwitchAndUnloadRestoresOrderedLoadedAndActiveScenesTwice()
        {
            var home = Setup();
            Assert.That(home.Length, Is.EqualTo(3));
            StringAssert.Contains("active=True", home[1]);
            StringAssert.Contains("loaded=False", home[2]);
            for (int i = 0; i < 2; i++)
            {
                DemoScenes.Open(first);
                Assert.AreEqual(first, SceneManager.GetActiveScene().path);
                Assert.IsTrue(DemoScenes.HasDemo);
                DemoScenes.Open(first);
                DemoScenes.Open(second);
                Assert.AreEqual(second, SceneManager.GetActiveScene().path);
                Assert.IsFalse(DemoScenes.KeepCurrent(() => false));
                Assert.IsTrue(DemoScenes.HasDemo);
                Assert.AreEqual(second, SceneManager.GetActiveScene().path);
                DemoScenes.Unload();
                CollectionAssert.AreEqual(home, Setup());
                Assert.IsFalse(DemoScenes.HasDemo);
                DemoScenes.Unload();
                CollectionAssert.AreEqual(home, Setup());
                Assert.IsTrue(AssetDatabase.LoadAssetAtPath<SceneAsset>(first));
                Assert.IsTrue(AssetDatabase.LoadAssetAtPath<SceneAsset>(second));
            }
        }

        [Test]
        public void BuiltDemoIncludesItsEditingSceneButManualActiveSceneChangesBlockUnload()
        {
            var home = Setup();
            var stage = folder + "/Generated.unity";
            DemoScenes.Open(stage, () => EditorSceneManager.OpenScene(second, OpenSceneMode.Additive),
                () => Save("Generated"));
            var main = SceneManager.GetActiveScene();
            Assert.AreEqual(stage, main.path);
            var editing = SceneManager.GetSceneByPath(second);
            Assert.IsTrue(editing.isLoaded);
            Assert.IsTrue(SceneManager.SetActiveScene(editing));
            Assert.AreEqual(second, SceneManager.GetActiveScene().path);
            var changed = Setup();
            Assert.Throws<InvalidOperationException>(DemoScenes.Unload);
            CollectionAssert.AreEqual(changed, Setup());
            Assert.IsTrue(SceneManager.SetActiveScene(main));
            Assert.AreEqual(stage, SceneManager.GetActiveScene().path);
            DemoScenes.Unload();
            CollectionAssert.AreEqual(home, Setup());
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<SceneAsset>(stage));
        }

        [Test]
        public void ExistingShowcaseKeepsItsOwnTimelineAndHealthSourceAfterReload()
        {
            var sources = ScriptableObject.CreateInstance<Sv.Unity.Timelines.SvWeave>();
            var timeline = ScriptableObject.CreateInstance<UnityEngine.Timeline.TimelineAsset>();
            var path = folder + "/Leader.playable";
            AssetDatabase.CreateAsset(sources, folder + "/Health.asset");
            AssetDatabase.CreateAsset(timeline, path);
            var existing = EditorSceneManager.OpenScene(first, OpenSceneMode.Additive);
            try
            {
                var owner = new GameObject("My custom Leader");
                SceneManager.MoveGameObjectToScene(owner, existing);
                var host = owner.AddComponent<Studio.Showcase.StudioShowcase>();
                Assert.IsNull(host.LeaderPull);
                Assert.IsNull(StudioShowcaseBuilder.AssignedTimeline(host));
                host.LeaderPull = sources;
                StudioShowcaseBuilder.AssignTimeline(host, timeline);
                Assert.That(EditorSceneManager.SaveScene(existing), Is.True);
                Assert.That(EditorSceneManager.CloseScene(existing, true), Is.True);
                string moved = folder + "/Player-selected name.playable";
                Assert.That(AssetDatabase.MoveAsset(path, moved), Is.Empty);
                existing = EditorSceneManager.OpenScene(first, OpenSceneMode.Additive);
                var restored = existing.GetRootGameObjects().Single().GetComponent<Studio.Showcase.StudioShowcase>();
                Assert.AreSame(sources, restored.LeaderPull);
                Assert.AreSame(AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>(moved),
                    StudioShowcaseBuilder.AssignedTimeline(restored));
                StudioShowcaseBuilder.AssignTimeline(restored, null);
                Assert.That(restored.LeaderTimeline.IsValid, Is.False);
            }
            finally
            {
                if (existing.IsValid()) EditorSceneManager.CloseScene(existing, true);
            }
        }

        [Test]
        public void ShowcaseRebuildCancelsBeforeSwitchAndReturnsHomeAfterSaving()
        {
            var home = Setup();
            DemoScenes.Open(first, () => EditorSceneManager.OpenScene(inactive, OpenSceneMode.Additive));
            var timeline = Setup();
            StudioShowcaseBuilder.RebuildDemo(second, () => false, _ => Assert.Fail("Cancelled rebuild ran."),
                () => Assert.Fail("Cancelled rebuild built dependencies."));
            CollectionAssert.AreEqual(timeline, Setup());

            Assert.Throws<OperationCanceledException>(() => StudioShowcaseBuilder.RebuildDemo(second, () => true,
                _ => throw new OperationCanceledException()));
            CollectionAssert.AreEqual(timeline, Setup());

            StudioShowcaseBuilder.RebuildDemo(second, () => true, destination =>
            {
                Assert.AreEqual(second, destination.path);
                EditorSceneManager.MarkSceneDirty(destination);
            });
            var showcase = SceneManager.GetActiveScene();
            Assert.AreEqual(second, showcase.path);
            Assert.IsTrue(showcase.isDirty);
            Assert.Throws<InvalidOperationException>(DemoScenes.Unload);
            Assert.IsTrue(showcase.isDirty);
            Assert.IsTrue(EditorSceneManager.SaveScene(showcase));
            DemoScenes.Unload();
            CollectionAssert.AreEqual(home, Setup());
        }

        [Test]
        public void MissingTargetAndCancelledBuildPreserveTheVisit()
        {
            DemoScenes.Open(first);
            string missing = folder + "/Missing.unity";
            var before = Setup();
            Assert.Throws<InvalidOperationException>(() => DemoScenes.Open(missing));
            Assert.Throws<OperationCanceledException>(() =>
                DemoScenes.Open(missing, buildMissing: () => throw new OperationCanceledException()));
            CollectionAssert.AreEqual(before, Setup());
            Assert.IsTrue(DemoScenes.HasDemo);
            DemoScenes.Unload();
            Assert.AreEqual(original, SceneManager.GetSceneAt(0).path);
        }

        [Test]
        public void FailedBuilderRestoresCleanScenesAndKeepsTheFirstReturnPoint()
        {
            var home = Setup();
            var missing = folder + "/Unavailable.unity";
            void Fail()
            {
                EditorSceneManager.OpenScene(second, OpenSceneMode.Single);
                throw new InvalidOperationException("Build stopped.");
            }

            var failure = Assert.Throws<InvalidOperationException>(() => DemoScenes.Open(missing, buildMissing: Fail));
            Assert.AreEqual("Build stopped.", failure.Message);
            CollectionAssert.AreEqual(home, Setup());
            Assert.IsFalse(DemoScenes.HasDemo);
            DemoScenes.Open(first);
            var before = Setup();
            Assert.Throws<OperationCanceledException>(() => DemoScenes.Open(missing, buildMissing: () =>
            {
                EditorSceneManager.OpenScene(second, OpenSceneMode.Single);
                throw new OperationCanceledException();
            }));
            CollectionAssert.AreEqual(before, Setup());
            Assert.IsTrue(DemoScenes.HasDemo);
            DemoScenes.Unload();
            CollectionAssert.AreEqual(home, Setup());
        }

        [Test]
        public void FailedPreparationLeavesDirtyWorkOpenAndAllowsReturnAfterSaving()
        {
            var home = Setup();
            Assert.Throws<InvalidOperationException>(() => DemoScenes.Open(first, () =>
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                throw new InvalidOperationException("Preparation failed.");
            }));
            var demo = SceneManager.GetActiveScene();
            Assert.AreEqual(first, demo.path);
            Assert.IsTrue(demo.isDirty);
            Assert.IsTrue(DemoScenes.HasDemo);
            Assert.Throws<InvalidOperationException>(DemoScenes.Unload);
            Assert.IsTrue(demo.isDirty);
            Assert.IsTrue(EditorSceneManager.SaveScene(demo));
            DemoScenes.Unload();
            CollectionAssert.AreEqual(home, Setup());
        }

        [Test]
        public void ChangedSetupBlocksSwitchAndUnloadUntilTheUserKeepsIt()
        {
            DemoScenes.Open(first);
            EditorSceneManager.OpenScene(second, OpenSceneMode.Additive);
            var before = Setup();
            Assert.Throws<InvalidOperationException>(() => DemoScenes.Open(original));
            Assert.Throws<InvalidOperationException>(DemoScenes.Unload);
            CollectionAssert.AreEqual(before, Setup());
            Assert.IsTrue(DemoScenes.KeepCurrent(() => true));
            Assert.IsFalse(DemoScenes.HasDemo);
            CollectionAssert.AreEqual(before, Setup());
        }

        [Test]
        public void DirtyOrUntitledScenesAreNeverReplaced()
        {
            DemoScenes.Open(first);
            var active = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(active);
            Assert.Throws<InvalidOperationException>(() => DemoScenes.Open(second));
            Assert.Throws<InvalidOperationException>(DemoScenes.Unload);
            Assert.IsTrue(active.isDirty);
            Assert.AreEqual(active, SceneManager.GetActiveScene());
            Assert.IsTrue(EditorSceneManager.SaveScene(active));
            DemoScenes.Unload();
            var untitled = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                Assert.Throws<InvalidOperationException>(() => DemoScenes.Open(second));
                Assert.IsTrue(untitled.isLoaded);
                Assert.IsFalse(DemoScenes.HasDemo);
            }
            finally
            {
                if (untitled.IsValid()) Assert.IsTrue(EditorSceneManager.CloseScene(untitled, true));
            }
        }

        [Test]
        public void MissingOriginalSceneBlocksUnloadWithoutClosingTheDemo()
        {
            DemoScenes.Open(first);
            var moved = folder + "/Moved.unity";
            Assert.IsEmpty(AssetDatabase.MoveAsset(inactive, moved));
            var error = Assert.Throws<InvalidOperationException>(DemoScenes.Unload);
            StringAssert.Contains(inactive, error.Message);
            Assert.AreEqual(first, SceneManager.GetActiveScene().path);
            Assert.IsTrue(DemoScenes.HasDemo);
            Assert.IsEmpty(AssetDatabase.MoveAsset(moved, inactive));
            DemoScenes.Unload();
            Assert.IsFalse(DemoScenes.HasDemo);
        }
    }

    public sealed class StudioPreviewTests
    {
        const string Url = "https://github.com/example/library/releases/download/media/menu-v1.jpg";
        static byte[] Still()
        {
            var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                image.Apply();
                return image.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(image); }
        }

        string folder;

        [SetUp]
        public void CreateFolder() => folder = Directory.CreateDirectory("Library/Studio/Test-" + Guid.NewGuid().ToString("N")).FullName;

        [TearDown]
        public void RemoveFolder() => Directory.Delete(folder, true);

        [Test]
        public void PreviewSelectionIgnoresBlankTokensWithoutExpandingRecordings()
        {
            var paths = StudioPreviewShots.Load().Shots.Select(shot => StudioPreview.Folder + "/" + shot.Preview + ".jpg").ToArray();
            var input = paths.Single(path => path.EndsWith("/inp - Input Lab.jpg", StringComparison.Ordinal));
            var time = paths.Single(path => path.EndsWith("/py - Time Lab.jpg", StringComparison.Ordinal));
            Assert.Greater(paths.Length, 2);
            string[] Selected(string only) => paths.Where(StudioPreviewRecorder.PreviewFilter(only)).ToArray();

            Assert.That(Selected(null), Is.EqualTo(paths));
            Assert.That(Selected(""), Is.EqualTo(paths));
            foreach (var only in new[] { "Input Lab", " iNpUt LaB ", "Input Lab,", ", Input Lab,, " })
                Assert.That(Selected(only), Is.EqualTo(new[] { input }), only);
            foreach (var only in new[] { "Input Lab, Time Lab", ", Input Lab, , Time Lab, " })
                Assert.That(Selected(only), Is.EquivalentTo(new[] { input, time }), only);
            foreach (var only in new[] { " ", ",", " , , ", "preview-that-does-not-exist" })
                Assert.That(Selected(only), Is.Empty, only);
            Assert.That(new[] { "ONE", "someone", "two" }.Where(StudioPreviewRecorder.PreviewFilter("one")),
                Is.EqualTo(new[] { "ONE", "someone" }));
        }

        [Test]
        public void FindAMechanicAcrossLibrariesAndRestoreTheCatalog()
        {
            var page = new ScrollView();
            var physics = new Label("py") { name = "studio-library" };
            var runner = new VisualElement { name = "studio-card", userData = "Switchback  Jump onto a ferry" };
            var joint = new VisualElement { name = "studio-card", userData = "Swing the hinge" };
            var other = new Label("tl") { name = "studio-library" };
            var jump = new VisualElement { name = "studio-card", userData = "Jump to marker" };
            var info = new Label("Info") { name = "studio-library-info" };
            page.Add(physics);
            page.Add(runner);
            page.Add(joint);
            page.Add(other);
            page.Add(jump);
            page.Add(info);
            Assert.That(StudioWindow.Filter(page, " jump   Py "), Is.EqualTo(1));
            Assert.That(physics.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(runner.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            foreach (var hidden in new VisualElement[] { joint, other, jump, info })
                Assert.That(hidden.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(StudioWindow.Filter(page, "jump"), Is.EqualTo(2));
            Assert.That(StudioWindow.Filter(page, "missing"), Is.Zero);
            Assert.That(StudioWindow.Filter(page, string.Empty), Is.EqualTo(3));
            foreach (var child in page.Children())
                Assert.That(child.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void PhysicsTimelinesHaveOneCardAndCanOpenBeforeSetup()
        {
            var demos = StudioDemos.All(StudioSettings.LoadOrCreate()).Where(d => d.OpenTimeline != null).ToArray();
            var manifest = StudioManifest.Load(".");
            Assert.AreEqual(5, demos.Length);
            foreach (var demo in demos)
            {
                var card = manifest.Find(demo.Title).Single();
                Assert.AreEqual("py", demo.Library);
                Assert.IsTrue(card.Playlist().First().IsVideo);
                Assert.That(card.Playlist().Count(m => m.kind == "image"), Is.GreaterThanOrEqualTo(2));
                if (demo.Scenes.Count > 0) Assert.AreSame(card, manifest.Match(demo.Title, demo.Scenes.Single()));
            }
        }

        [Test]
        public void CopyOfAPhysicsSceneKeepsItsOwnCardBesideTheOriginal()
        {
            var original = StudioDemos.Timelines().FirstOrDefault(t => t.exists);
            if (!original.exists) Assert.Ignore("Build a physics Timeline demo first.");
            var copy = AssetDatabase.GenerateUniqueAssetPath(original.stage);
            Assert.AreNotEqual(original.stage, copy);
            Assert.IsTrue(AssetDatabase.CopyAsset(original.stage, copy));
            try
            {
                var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
                var builtIn = demos.Single(d => d.Scenes.Contains(original.stage));
                Assert.IsNotNull(builtIn.OpenTimeline);
                CollectionAssert.AreEqual(new[] { original.stage }, builtIn.Scenes);
                Assert.IsFalse(demos.Any(d => d.Scenes.Contains(original.actors)));
                var custom = demos.Single(d => d.Scenes.Contains(copy));
                Assert.IsNull(custom.OpenTimeline);
                Assert.AreEqual("py", custom.Library);
                if (custom.Scenes.Count == 1) Assert.AreEqual(Path.GetFileNameWithoutExtension(copy), custom.Title);
            }
            finally
            {
                AssetDatabase.DeleteAsset(copy);
            }
        }

        [Test]
        public void AnimationStageKeepsTheOriginalRecordingAndSampleAccessible()
        {
            const string stage = "Assets/Samples/Studio Animation/Showcase.unity";
            if (!File.Exists(stage)) Assert.Ignore("Run Studio > Set Up All Demos first.");
            var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            var showcase = demos.Single(d => d.Package == "com.sa.unity" && d.Title == "Showcase and Crowd");
            Assert.That(showcase.Scenes, Is.EqualTo(new[] { stage }));
            Assert.IsTrue(File.Exists(showcase.SampleScene));
            Assert.AreNotEqual(stage, showcase.SampleScene);
            var scenes = demos.SelectMany(d => d.Scenes).ToList();
            Assert.IsFalse(scenes.Contains("Assets/Phone/Launcher.unity"));
            if (demos.Any(d => d.Package == "com.sa.unity.reactions" && d.Imported && d.Scenes.Count > 0))
                Assert.LessOrEqual(scenes.Count(s => Path.GetFileName(s) == "ReactionsDemoUAL.unity"), 1);
            var window = ScriptableObject.CreateInstance<StudioWindow>();
            try
            {
                window.Rebuild();
                var card = window.rootVisualElement.Query<VisualElement>("studio-card").ToList()
                    .Single(c => c.Q<Label>("studio-title").text == showcase.Title);
                var labels = card.Query<Label>().ToList().Select(label => label.text).ToList();
                Assert.IsNotNull(card.Q<StudioPreview>());
                Assert.IsTrue(labels.Any(text => text != null && text.Contains("Move step")));
                Assert.IsTrue(labels.Any(text => text != null && text.Contains("original sample")));
                CollectionAssert.IsSubsetOf(new[] { "Open", "Play", "Open sample" },
                    card.Query<Button>().ToList().Select(button => button.text).ToArray());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void AbsentOrBrokenManifestKeepsPlaceholder()
        {
            Assert.That(StudioManifest.Load(folder), Is.Null);
            File.WriteAllText(Path.Combine(folder, "studio-demos.json"), "{");
            Assert.That(StudioManifest.Load(folder), Is.Null);
            var preview = new StudioPreview(null);
            Assert.That(preview.Sheet, Is.Null);
            Assert.That(preview.Q<Label>("studio-placeholder").text, Is.EqualTo("No preview"));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void SameSampleMatchesBySceneAndFirstVideoPlaysBeforeOtherItems()
        {
            File.WriteAllText(Path.Combine(folder, "studio-demos.json"),
                @"{""demos"":[{""sample"":""Force"",""scene"":""A""},{""sample"":""Force"",""scene"":""B"",
                  ""media"":[{""kind"":""image""},{""kind"":""video"",""seconds"":6,""captions"":[
                    {""start"":0,""end"":3,""text"":""Before""},{""start"":3,""end"":6,""text"":""After""}]},{""kind"":""video""}]}]}");
            var manifest = StudioManifest.Load(folder);
            var card = manifest.Match("Force", "Assets/Samples/B.unity");
            Assert.That(manifest.Match("Other", "B"), Is.Null);
            Assert.That(card.Playlist(), Is.EqualTo(new[] { card.media[1], card.media[0], card.media[2] }));
            Assert.That(card.media[1].Duration, Is.EqualTo(6));
            Assert.That(card.media[1].CaptionAt(2.9f), Is.EqualTo("Before"));
            Assert.That(card.media[1].CaptionAt(3), Is.EqualTo("After"));
            Assert.That(card.media[1].CaptionAt(6), Is.Empty);
        }

        [UnityTest]
        public IEnumerator ReadCaptionChangesInsideOneSpriteFrame() =>
            CaptionChangesWithinFrame("com.gi.entities", "Read", 5.4d, 5.5d);

        [UnityTest]
        public IEnumerator ParcelCaptionChangesInsideOneSpriteFrame() =>
            CaptionChangesWithinFrame(null, "Parcel Factory", 1.11d, 1.21d);

        [UnityTest]
        public IEnumerator ParcelCaptionHidesInsideOneSpriteFrame() =>
            CaptionChangesWithinFrame(null, "Parcel Factory", 3.17d, 3.27d);

        [UnityTest]
        public IEnumerator ParcelCaptionAppearsInsideOneSpriteFrame() =>
            CaptionChangesWithinFrame(null, "Parcel Factory", 5.44d, 5.54d);

        IEnumerator CaptionChangesWithinFrame(string package, string sample, double before, double after)
        {
            var manifest = package == null ? StudioManifest.Load(".") : StudioManifest.Installed()[package];
            Assert.IsNotNull(manifest);
            var authored = manifest.Find(sample).Single().media.Single(item => item.IsVideo);
            var media = new StudioMedia
            {
                kind = authored.kind, url = Url, seconds = authored.seconds,
                captions = authored.captions, captionAtTop = authored.captionAtTop
            };
            var frame = (int)(before * StudioPreview.Frames / media.Duration);
            Assert.AreEqual(frame, (int)(after * StudioPreview.Frames / media.Duration));
            string first = media.CaptionAt((float)before);
            string second = media.CaptionAt((float)after);
            Assert.AreNotEqual(first, second, "The authored timing moves to a different caption inside this frame.");

            int width = StudioPreview.Columns * StudioPreview.FrameWidth;
            int height = StudioPreview.Rows * StudioPreview.FrameHeight;
            var sheet = new Texture2D(width, height, TextureFormat.RGBA32, false);
            byte[] data;
            try
            {
                sheet.SetPixels32(new Color32[width * height]);
                sheet.Apply();
                data = sheet.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(sheet); }
            var cache = new StudioMediaCache(folder, (_, _) => Task.FromResult(data));
            var preview = new StudioPreview(new StudioCard { media = new[] { media } }, cache);
            bool animate = StudioPreview.Animate;
            try
            {
                StudioPreview.Animate = false;
                var deadline = EditorApplication.timeSinceStartup + 10;
                while (preview.Sheet == null && EditorApplication.timeSinceStartup < deadline)
                {
                    preview.UpdatePreview(true);
                    yield return null;
                }
                Assert.IsNotNull(preview.Sheet, "Decode the owned synthetic sprite sheet.");
                var decoded = preview.Sheet;
                var clock = typeof(StudioPreview).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(clock);
                var caption = preview.Q<Label>("studio-caption");
                var image = preview.Q<Image>();

                clock.SetValue(preview, before);
                preview.UpdatePreview(true);
                Assert.AreEqual(frame, preview.ShownFrame);
                Assert.AreEqual(StudioPreview.FrameRect(frame), image.uv);
                Assert.AreEqual(first, caption.text);
                Assert.AreEqual(first.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex, caption.style.display.value);

                clock.SetValue(preview, after);
                preview.UpdatePreview(true);
                Assert.AreSame(decoded, preview.Sheet);
                Assert.AreEqual(frame, preview.ShownFrame);
                Assert.AreEqual(StudioPreview.FrameRect(frame), image.uv);
                Assert.AreEqual(second, caption.text, "Author timings are independent of the current sprite frame.");
                Assert.AreEqual(second.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex, caption.style.display.value);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                preview.UpdatePreview(false);
                StudioPreview.Animate = animate;
            }
        }

        [UnityTest]
        public IEnumerator FailedUrlKeepsThePlaceholderWithoutRepeatingRequests()
        {
            var attempts = 0;
            var cache = new StudioMediaCache(folder, (_, _) =>
            {
                Interlocked.Increment(ref attempts);
                throw new HttpRequestException("Offline");
            });
            var card = new StudioCard { media = new[] { new StudioMedia { kind = "video", url = Url } } };
            var preview = new StudioPreview(card, cache);
            var deadline = EditorApplication.timeSinceStartup + 10;
            while (Volatile.Read(ref attempts) == 0 && EditorApplication.timeSinceStartup < deadline)
            {
                preview.UpdatePreview(true);
                yield return null;
            }
            var settle = EditorApplication.timeSinceStartup + 0.35;
            while (EditorApplication.timeSinceStartup < settle)
            {
                preview.UpdatePreview(true);
                yield return null;
            }
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(preview.Sheet, Is.Null);
            Assert.That(preview.Q<Label>("studio-placeholder").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            preview.UpdatePreview(false);
            deadline = EditorApplication.timeSinceStartup + 10;
            while (Volatile.Read(ref attempts) < 2 && EditorApplication.timeSinceStartup < deadline)
            {
                preview.UpdatePreview(true);
                yield return null;
            }
            Assert.That(attempts, Is.EqualTo(2), "Reopening the card retries a failed download.");
            preview.UpdatePreview(false);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator OffscreenPreviewWaitsAndReleasesItsDecodedTexture()
        {
            var data = Still();
            var attempts = 0;
            var cache = new StudioMediaCache(folder, (_, _) =>
            {
                Interlocked.Increment(ref attempts);
                return Task.FromResult(data);
            });
            var card = new StudioCard { media = new[] { new StudioMedia { kind = "image", url = Url } } };
            var preview = new StudioPreview(card, cache);
            preview.UpdatePreview(false);
            Assert.That(attempts, Is.Zero);
            try
            {
                var deadline = EditorApplication.timeSinceStartup + 10;
                while (preview.Sheet == null && EditorApplication.timeSinceStartup < deadline)
                {
                    preview.UpdatePreview(true);
                    yield return null;
                }
                Assert.That(attempts, Is.EqualTo(1));
                Assert.That(preview.Sheet, Is.Not.Null);
                Assert.That(preview.Q<Label>("studio-placeholder").style.display.value, Is.EqualTo(DisplayStyle.None));
                var decoded = preview.Sheet;
                preview.UpdatePreview(false);
                Assert.That(preview.Sheet, Is.Null);
                Assert.That(decoded == null, Is.True, "Leaving the viewport should destroy the decoded texture.");
            }
            finally { preview.UpdatePreview(false); }
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task OversizedOrTruncatedDownloadsDoNotEnterTheCache()
        {
            var data = Still();
            data[16] = 1;
            var cache = new StudioMediaCache(folder, (_, _) => Task.FromResult(data));
            Assert.That(await cache.Read(Url, CancellationToken.None), Is.Null);
            data = data.Take(24).ToArray();
            Assert.That(await cache.Read(Url, CancellationToken.None), Is.Null);
            Assert.That(Directory.GetFiles(folder), Is.Empty);
        }

        [Test]
        public async Task CacheServesASecondRequestOfflineAndRejectsNonReleaseUrls()
        {
            var data = Still();
            var attempts = 0;
            var cache = new StudioMediaCache(folder, (_, _) =>
            {
                attempts++;
                return Task.FromResult(data);
            });
            var token = CancellationToken.None;
            Assert.That(await cache.Read(null, token), Is.Null);
            Assert.That(await cache.Read("file:///example.png", token), Is.Null);
            Assert.That(await cache.Read("https://github.com/example/library/blob/main/test.jpg", token), Is.Null);
            Assert.That(await cache.Read(Url, token), Is.EqualTo(data));
            Assert.That(attempts, Is.EqualTo(1));
            var offline = new StudioMediaCache(folder, (_, _) => throw new HttpRequestException());
            Assert.That(await offline.Read(Url, token), Is.EqualTo(data));
            Assert.That(await offline.Read(Url + "2", token), Is.Null);
        }
    }
}
