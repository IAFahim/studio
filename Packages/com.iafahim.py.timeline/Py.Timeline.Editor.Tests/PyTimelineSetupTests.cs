using System;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public sealed class PyTimelineSetupTests
    {
        Scene test;
        string folderId;
        string folder;
        string Path => folder + "/Start.playable";

        [SetUp]
        public void SetUp()
        {
            test = EditorSceneManager.NewPreviewScene();
            folderId = AssetDatabase.CreateFolder("Assets", "PyTimelineTest" + Guid.NewGuid().ToString("N"));
            folder = AssetDatabase.GUIDToAssetPath(folderId);
            Assert.IsTrue(AssetDatabase.IsValidFolder(folder));
        }

        [TearDown]
        public void TearDown()
        {
            if (test.IsValid() && test.isLoaded) EditorSceneManager.ClosePreviewScene(test);
            if (!string.IsNullOrEmpty(folderId) && AssetDatabase.GUIDToAssetPath(folderId) == folder)
                AssetDatabase.DeleteAsset(folder);
        }

        GameObject Spawn(GameObject target)
        {
            SceneManager.MoveGameObjectToScene(target, test);
            return target;
        }

        T Asset<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, folder + "/" + name + ".asset");
            return asset;
        }

        static TlClipData Starter(TimelineAsset timeline)
        {
            var track = timeline.GetOutputTracks().OfType<TlTrack>().Single();
            var clip = track.GetClips().Single();
            Assert.IsTrue(AssetDatabase.Contains(track));
            Assert.IsTrue(AssetDatabase.Contains(clip.asset));
            return ((TlClip)clip.asset).Data;
        }

        static PyPhysicsBlock Block<T>() where T : TlClipData =>
            PyPhysicsBlocks.All.Single(item => item.Type == typeof(T));

        [Test]
        public void EveryGeneratedPhysicsClipHasOneFreshBlock()
        {
            var types = typeof(Py_Timeline_ImpulseClip_TlData).Assembly.GetTypes()
                .Where(t => t.Name.StartsWith("Py_Timeline_", StringComparison.Ordinal) &&
                    !t.IsAbstract && typeof(TlClipData).IsAssignableFrom(t)).ToArray();
            CollectionAssert.AreEquivalent(types, PyPhysicsBlocks.All.Select(block => block.Type));
            Assert.AreEqual(32, types.Length);
            Assert.AreEqual(types.Length, PyPhysicsBlocks.All.Select(block => block.Menu).Distinct().Count());
            foreach (var block in PyPhysicsBlocks.All)
            {
                var sample = block.Create(null, 1);
                StringAssert.StartsWith("Physics/", sample.MenuName);
                Assert.AreNotSame(sample, block.Create(null, 1));
                Assert.Greater(block.Length, 0);
            }
        }

        [Test]
        public void EveryPhysicsTrackNamesItsRequiredComponentAndMovementRequiresCharacterInput()
        {
            var track = ScriptableObject.CreateInstance<TlTrack>();
            var receiver = Spawn(new GameObject("Character"));
            try
            {
                Assert.IsNull(PyPhysicsBlocks.MissingComponent(track, receiver));
                foreach (var block in PyPhysicsBlocks.All)
                {
                    track.Template = block.Create(null, 0);
                    var expected = block.Group switch
                    {
                        PyBlockGroup.Character or PyBlockGroup.Platformer => typeof(PyCharacterAuthoring),
                        PyBlockGroup.Vehicle => typeof(PyVehicleAuthoring),
                        PyBlockGroup.Joint or PyBlockGroup.Drive or PyBlockGroup.Limits => typeof(PyJointAuthoring),
                        _ => typeof(PyBodyAuthoring)
                    };
                    Assert.AreEqual(expected, PyPhysicsBlocks.MissingComponent(track, receiver), block.Menu);
                }
                track.Template = new Py_Timeline_MovementClip_TlData();
                Undo.IncrementCurrentGroup();
                Undo.AddComponent<PyCharacterAuthoring>(receiver);
                Undo.FlushUndoRecordObjects();
                Assert.IsNull(PyPhysicsBlocks.MissingComponent(track, receiver));
                Undo.PerformUndo();
                Assert.AreEqual(typeof(PyCharacterAuthoring), PyPhysicsBlocks.MissingComponent(track, receiver));
                receiver.AddComponent<PyVehicleAuthoring>();
                Assert.AreEqual(typeof(PyCharacterAuthoring), PyPhysicsBlocks.MissingComponent(track, receiver));
                track.Template = new Py_Timeline_JumpClip_TlData();
                Assert.AreEqual(typeof(PyCharacterAuthoring), PyPhysicsBlocks.MissingComponent(track, receiver));
                track.Template = new Py_Timeline_SteeringClip_TlData();
                Assert.IsNull(PyPhysicsBlocks.MissingComponent(track, receiver));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(track);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CharacterShapeSetupBelongsToTheReceiver(bool prefab)
        {
            var source = Spawn(new GameObject("Skater"));
            source.AddComponent<PyCharacterAuthoring>().Character = Asset<PyCharacterAsset>("Standing");
            var target = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(
                PrefabUtility.SaveAsPrefabAsset(source, folder + "/Skater.prefab"), test) : source;
            var track = ScriptableObject.CreateInstance<TlTrack>();
            try
            {
                track.Template = new Py_Timeline_ShapeClip_TlData();
                Assert.AreEqual(typeof(PyCharacterPresets), PyPhysicsBlocks.MissingComponent(track, target));
                Undo.IncrementCurrentGroup();
                var list = Undo.AddComponent<PyCharacterPresets>(target);
                Undo.FlushUndoRecordObjects();
                Assert.IsNull(PyPhysicsBlocks.MissingComponent(track, target));
                Assert.IsFalse(target.GetComponent<PyBodyAuthoring>());
                if (prefab) Assert.IsFalse(source.GetComponent<PyCharacterPresets>());
                Undo.PerformUndo();
                Assert.IsFalse(list);
                Undo.PerformRedo();
                list = target.GetComponent<PyCharacterPresets>();
                var shape = Block<Py_Timeline_ShapeClip_TlData>();
                var owner = target.AddComponent<PlayableDirector>();
                Assert.IsTrue(PyPhysicsBlocks.Compatible(owner, shape));
                list.enabled = false;
                Assert.IsFalse(PyPhysicsBlocks.Compatible(owner, shape));
                Assert.IsFalse(PyPhysicsBlocks.Compatible(owner, Block<Py_Timeline_ColliderClip_TlData>()));
                UnityEngine.Object.DestroyImmediate(target);
                Assert.IsNull(PyPhysicsBlocks.MissingComponent(track, target));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(track);
            }
        }

        [Test]
        public void CharacterShapeTemplateKeepsTheChosenSlotAndWarningsFollowTheBoundTarget()
        {
            var root = Spawn(new GameObject("Scene")).AddComponent<PyTimelineScene>();
            root.GetComponent<PyWorldAuthoring>().Settings = Asset<PyWorldAsset>("World");
            var actor = Spawn(new GameObject("Actor"));
            actor.transform.SetParent(root.transform);
            var asset = Asset<PyCharacterAsset>("Original");
            actor.AddComponent<PyCharacterAuthoring>().Character = asset;
            var list = actor.AddComponent<PyCharacterPresets>();
            list.Presets = new[] { asset, Asset<PyCharacterAsset>("Low") };
            var owner = Spawn(new GameObject("Timeline")).AddComponent<PlayableDirector>();
            owner.transform.SetParent(root.transform);
            var timeline = TlTimelines.CreateAsset();
            AssetDatabase.CreateAsset(timeline, Path);
            owner.playableAsset = timeline;
            var block = Block<Py_Timeline_ShapeClip_TlData>();
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(owner, actor, block, 0, 10, 2, out var clip, out var problem), problem);
            var track = (TlTrack)clip.GetParentTrack();
            Assert.AreEqual(2, ((Py_Timeline_ShapeClip_TlData)track.Template).Preset);
            Assert.AreNotSame(track.Template, ((TlClip)clip.asset).Data);
            Assert.IsEmpty(PyCharacterPresetsInspector.Warnings(list));
            list.Presets = new[] { asset };
            StringAssert.Contains("preset 2", PyCharacterPresetsInspector.Warnings(list).Single());
            owner.SetGenericBinding(track, null);
            Assert.IsEmpty(PyCharacterPresetsInspector.Warnings(list));
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(owner, actor, block, 0, 10, 1, out var replacement, out problem), problem);
            Assert.AreNotSame(track, replacement.GetParentTrack());
            var local = actor.AddComponent<PlayableDirector>();
            Assert.IsTrue(PyPhysicsBlocks.Compatible(local, block));
            actor.SetActive(false);
            Assert.IsFalse(PyPhysicsBlocks.Compatible(local, block));
        }

        [Test]
        public void SavedMovementBindingsDriveBothActorsAfterReopeningAndExportSeparateStarts()
        {
            var root = Spawn(new GameObject("Course")).AddComponent<PyTimelineScene>();
            root.GetComponent<PyWorldAuthoring>().Settings = Asset<PyWorldAsset>("World");
            var profile = Asset<PyCharacterAsset>("Runner");
            var owner = Spawn(new GameObject("Walk")).AddComponent<PlayableDirector>();
            owner.transform.SetParent(root.transform, false);
            owner.playOnAwake = true;
            var timeline = TlTimelines.CreateAsset();
            AssetDatabase.CreateAsset(timeline, Path);
            owner.playableAsset = timeline;
            void Bind(string name, float x, float direction)
            {
                var actor = Spawn(new GameObject(name));
                actor.transform.SetParent(root.transform, false);
                actor.transform.localPosition = new Vector3(x, 2, 0);
                actor.AddComponent<PyCharacterAuthoring>().Character = profile;
                var move = Block<Py_Timeline_MovementClip_TlData>();
                Assert.IsTrue(PyPhysicsBlocks.TryAdd(owner, actor, move, 0, 60, 0, out var clip, out var message), message);
                ((TlClip)clip.asset).Data = new Py_Timeline_MovementClip_TlData { Right = direction };
                EditorUtility.SetDirty(clip.asset);
            }
            Bind("East", 10, 1);
            Bind("West", -10, -1);
            AssetDatabase.SaveAssetIfDirty(timeline);
            var prefab = folder + "/Course.prefab";
            Assert.IsNotNull(PrefabUtility.SaveAsPrefabAsset(root.gameObject, prefab));
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            AssetDatabase.ImportAsset(prefab, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), test);
            var scene = instance.GetComponent<PyTimelineScene>();
            var director = instance.GetComponentInChildren<PlayableDirector>();
            var tracks = ((TimelineAsset)director.playableAsset).GetOutputTracks().OfType<TlTrack>().ToArray();
            Assert.AreEqual(2, tracks.Length);
            var east = instance.transform.Find("East");
            var west = instance.transform.Find("West");
            Assert.AreSame(east.gameObject, director.GetGenericBinding(tracks[0]));
            Assert.AreSame(west.gameObject, director.GetGenericBinding(tracks[1]));
            using (var preview = new PyPreviewCache(scene, director))
            {
                int Slot(Transform actor) => Array.FindIndex(preview.Actors, item => item.Transform == actor);
                preview.Seek(25, false, false);
                var right = preview.Frame(25, Slot(east)).Position;
                var left = preview.Frame(25, Slot(west)).Position;
                Assert.Greater(right.x, 10f);
                Assert.Less(left.x, -10f);
                preview.Seek(0, false, false);
                preview.Seek(25, false, false);
                Assert.AreEqual(right, preview.Frame(25, Slot(east)).Position);
                Assert.AreEqual(left, preview.Frame(25, Slot(west)).Position);
                Assert.AreEqual(Vector3.zero, director.transform.position);
            }

            var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "py-walk-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(directory);
            try
            {
                PyTimelineJson.Write(scene, directory);
                JsonDocument Read(string name) => JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(directory, name + ".json")));
                using var rig = Read("py.rig");
                var rows = rig.RootElement.GetProperty("actors").EnumerateArray().ToDictionary(item => item.GetProperty("key").GetString());
                void Check(string key, string suffix, float direction)
                {
                    var starts = rows[key].GetProperty("starts").EnumerateArray().Single();
                    string name = starts.GetProperty("timeline").GetString();
                    Assert.AreEqual("Start__tl_actor" + suffix, name);
                    using var file = Read(name);
                    var clip = file.RootElement.GetProperty("tracks").EnumerateArray()
                        .SelectMany(track => track.GetProperty("clips").EnumerateArray()).Single();
                    Assert.AreEqual(direction, clip.GetProperty("data").GetProperty("Right").GetSingle());
                }
                Check("East", "10", 1f);
                Check("West", "01", -1f);
            }
            finally
            {
                System.IO.Directory.Delete(directory, true);
            }
        }

        [Test]
        public void WalkTargetsTwoCharactersIndependentlyAcrossReimportAndRebind()
        {
            var root = Spawn(new GameObject("GamePlay")).AddComponent<PyTimelineScene>();
            root.GetComponent<PyWorldAuthoring>().Settings = Asset<PyWorldAsset>("World");
            var rig = Spawn(new GameObject("Raider"));
            rig.transform.SetParent(root.transform);
            var director = Spawn(new GameObject("Walk")).AddComponent<PlayableDirector>();
            director.transform.SetParent(rig.transform);
            var timeline = TlTimelines.CreateAsset();
            AssetDatabase.CreateAsset(timeline, Path);
            director.playableAsset = timeline;
            var profile = Asset<PyCharacterAsset>("Shared");
            GameObject Runner(Transform parent)
            {
                var child = Spawn(new GameObject("Character"));
                child.transform.SetParent(parent);
                child.AddComponent<PyCharacterAuthoring>().Character = profile;
                return child;
            }
            var a = Runner(rig.transform);
            var b = Runner(root.transform);
            var move = Block<Py_Timeline_MovementClip_TlData>();
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, a, move, 0, 30, 0, out var first, out var error), error);
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, b, move, 0, 30, 0, out var second, out error), error);
            Assert.AreNotSame(first.GetParentTrack(), second.GetParentTrack());
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, a, move, 1, 10, 0, out _, out _));
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, move, 30, 10, 0, out _, out _));
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, a, Block<Py_Timeline_GravityClip_TlData>(), 30, 10, 0, out _, out _));
            AssetDatabase.SaveAssetIfDirty(timeline);
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var tracks = ((TimelineAsset)director.playableAsset).GetOutputTracks().OfType<TlTrack>().ToArray();
            Assert.AreEqual(2, tracks.Length);
            Assert.AreSame(a, director.GetGenericBinding(tracks[0]));
            Assert.AreSame(b, director.GetGenericBinding(tracks[1]));
            var other = Spawn(new GameObject("Walk")).AddComponent<PlayableDirector>();
            other.transform.SetParent(root.transform);
            other.playableAsset = director.playableAsset;
            other.SetGenericBinding(tracks[0], b);
            Assert.AreSame(a, director.GetGenericBinding(tracks[0]));
            a.SetActive(false);
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, a, move, 30, 10, 0, out _, out _));
            a.SetActive(true);
            director.SetGenericBinding(tracks[0], null);
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, a, move, 0, 10, 0, out var replacement, out error), error);
            Assert.AreNotSame(tracks[0], replacement.GetParentTrack());
            director.SetGenericBinding(tracks[0], b);
            Assert.AreSame(b, director.GetGenericBinding(tracks[0]));
        }

        [Test]
        public void SameImpulseOnTwoBodiesUsesDifferentTracksAndUndoRestoresBindings()
        {
            var owner = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            Assert.IsTrue(PyTimelineSetup.TryCreate(owner, Path, out var director, out var error), error);
            var other = Spawn(new GameObject("Other"));
            other.transform.SetParent(owner.transform.parent);
            other.AddComponent<PyBodyAuthoring>().Body = owner.GetComponent<PyBodyAuthoring>().Body;
            var timeline = (TimelineAsset)director.playableAsset;
            var original = timeline.GetOutputTrack(0);
            var impulse = Block<Py_Timeline_ImpulseClip_TlData>();
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, other, impulse, 0, 10, 0, out var clip, out error), error);
            Assert.AreSame(other, director.GetGenericBinding(clip.GetParentTrack()));
            Assert.IsNull(director.GetGenericBinding(original));
            Undo.PerformUndo();
            Assert.AreEqual(1, timeline.GetOutputTracks().Count());
            Undo.PerformRedo();
            Assert.AreSame(other, director.GetGenericBinding(timeline.GetOutputTrack(1)));
            UnityEngine.Object.DestroyImmediate(other);
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, other, impulse, 45, 10, 0, out _, out _));
        }

        [Test]
        public void NewBlockAffectsThePreviewAndRestoresWithUndoAndRedo()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            var root = actor.GetComponentInParent<PyTimelineScene>();
            var timeline = (TimelineAsset)director.playableAsset;
            Vector3 Sample()
            {
                using var cache = new PyPreviewCache(root, director);
                return cache.Seek(45, false, false).Position;
            }
            var normal = Sample();
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, Block<Py_Timeline_GravityClip_TlData>(), 0, 60, 0, out var clip, out error, selectClip: true), error);
            Assert.AreSame(clip, UnityEditor.Timeline.TimelineEditor.selectedClip);
            Assert.AreEqual(0.2f, ((Py_Timeline_GravityClip_TlData)((TlClip)clip.asset).Data).Factor);
            var light = Sample();
            Assert.Greater(light.y, normal.y + 1f);
            Assert.AreEqual(2, timeline.GetOutputTracks().Count());
            Undo.PerformUndo();
            Assert.AreEqual(1, timeline.GetOutputTracks().Count());
            Assert.AreEqual(normal, Sample());
            Undo.PerformRedo();
            Assert.AreEqual(light, Sample());
            AssetDatabase.SaveAssetIfDirty(timeline);
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            Assert.AreEqual(light, Sample());
            Assert.AreEqual(Vector3.zero, actor.transform.position);
        }

        [Test]
        public void ExistingRowAllowsAdjacentTicksAndRejectsOverlapMuteLockAndInvalidLengths()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            var timeline = (TimelineAsset)director.playableAsset;
            var track = timeline.GetOutputTrack(0);
            var block = Block<Py_Timeline_ImpulseClip_TlData>();
            int end = (int)TlTimelinePacker.Ticks(track.GetClips().Single().end, TlProjectSettings.instance.TicksPerSecond);
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, block, end - 1, 12, 0, out _, out error));
            StringAssert.Contains("occupies", error);
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, block, end, 0, 0, out _, out _));
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, block, -1, 12, 0, out _, out _));
            track.muted = true;
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, block, end, 12, 0, out _, out _));
            track.muted = false;
            track.locked = true;
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, block, end, 12, 0, out _, out _));
            track.locked = false;
            Assert.AreEqual(1, track.GetClips().Count());
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, block, end, 12, 0, out var second, out error), error);
            Assert.AreSame(track, second.GetParentTrack());
            Assert.AreEqual(2, track.GetClips().Count());
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, block, 150, 15, 0, out var late, out error), error);
            Assert.AreEqual(late.end, timeline.fixedDuration, 1e-9);
            Undo.PerformUndo();
            Assert.AreEqual(2, track.GetClips().Count());
            Assert.AreEqual(2d, timeline.fixedDuration, 1e-9);
        }

        [Test]
        public void ShapeBlockUsesTheSelectedAssetOnlyForItsOwnTicks()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            var shape = Block<Py_Timeline_ShapeClip_TlData>();
            Assert.IsFalse(PyPhysicsBlocks.TryAdd(director, shape, 12, 20, 1, out _, out _));
            Assert.IsFalse(PyPhysicsBlocks.Compatible(director, Block<Py_Timeline_AccelerationClip_TlData>()));
            Assert.IsFalse(PyPhysicsBlocks.Compatible(director, Block<Py_Timeline_PlatformMoveClip_TlData>()));
            var asset = Asset<PyBodyAsset>("Box");
            asset.Shape = PyShapeKind.Box;
            actor.GetComponent<PyTimelinePresets>().Presets = new[] { asset };
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, shape, 12, 20, 1, out _, out error), error);
            using var cache = new PyPreviewCache(actor.GetComponentInParent<PyTimelineScene>(), director);
            cache.Seek(60, false, false);
            foreach (int tick in new[] { 11, 12, 31, 32 })
            {
                var frame = cache.Frame(tick, cache.DirectorIndex);
                Assert.IsTrue(cache.TryShape(frame, out var geometry));
                Assert.AreEqual(tick >= 12 && tick < 32 ? PyShapeKind.Box : PyShapeKind.Sphere, geometry.Kind, $"Tick {tick}");
            }
        }

        [Test]
        public void NewPresetCopiesShapeAndMaterialWithoutChangingTheOriginalOrLosingTheAssetOnUndo()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            var original = actor.GetComponent<PyBodyAuthoring>().Body;
            var palette = actor.GetComponent<PyTimelinePresets>();
            var previous = Asset<PyBodyAsset>("Original slot");
            palette.Presets = new[] { previous };
            var draft = UnityEngine.Object.Instantiate(original);
            string path = folder + "/Small capsule.asset";
            try
            {
                draft.hideFlags = HideFlags.HideAndDontSave;
                draft.Shape = PyShapeKind.Capsule;
                draft.Height = 0.8f;
                draft.Radius = 0.25f;
                draft.Friction = 0.123f;
                draft.GroupIndex = -5;
                Assert.IsTrue(PyPresetCreator.TrySave(director, draft, path, out int slot, out error), error);
                Assert.AreEqual(2, slot);
                var saved = AssetDatabase.LoadAssetAtPath<PyBodyAsset>(path);
                Assert.IsTrue(saved);
                Assert.AreNotSame(draft, saved);
                Assert.AreEqual(HideFlags.None, saved.hideFlags);
                Assert.AreEqual(PyShapeKind.Sphere, original.Shape);
                Assert.AreEqual(PyShapeKind.Capsule, saved.Shape);
                Assert.AreEqual(0.123f, saved.Friction);
                Assert.AreEqual(-5, saved.GroupIndex);
                CollectionAssert.AreEqual(new[] { previous, saved }, palette.Presets);
                Undo.PerformUndo();
                CollectionAssert.AreEqual(new[] { previous }, palette.Presets);
                Assert.AreSame(saved, AssetDatabase.LoadMainAssetAtPath(path));
                Undo.PerformRedo();
                CollectionAssert.AreEqual(new[] { previous, saved }, palette.Presets);
                Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, Block<Py_Timeline_ShapeClip_TlData>(), 10, 18, slot,
                    out _, out error), error);
                using var run = new PyPreviewCache(actor.GetComponentInParent<PyTimelineScene>(), director);
                run.Seek(30, false, false);
                foreach (int frame in new[] { 9, 10, 27, 28 })
                {
                    Assert.IsTrue(run.TryShape(run.Frame(frame, run.DirectorIndex), out var shape));
                    Assert.AreEqual(frame >= 10 && frame < 28 ? PyShapeKind.Capsule : PyShapeKind.Sphere, shape.Kind);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(draft); }
        }

        [Test]
        public void FailedPresetCreationLeavesSceneAndAssetsIntactAndANewPaletteCanBeUndone()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            UnityEngine.Object.DestroyImmediate(actor.GetComponent<PyTimelinePresets>());
            var source = actor.GetComponent<PyBodyAuthoring>().Body;
            var occupied = Asset<PyBodyAsset>("Existing");
            string path = folder + "/Copy.asset";
            foreach (string invalid in new[] { Path, folder + "/../Copy.asset", "Packages/copy.asset", AssetDatabase.GetAssetPath(occupied) })
                Assert.IsFalse(PyPresetCreator.TrySave(director, source, invalid, out _, out _));
            Assert.AreSame(occupied, AssetDatabase.LoadMainAssetAtPath(folder + "/Existing.asset"));
            occupied.BoxSize = Vector3.zero;
            Assert.IsFalse(PyPresetCreator.TrySave(director, occupied, path, out _, out _));
            Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(path));
            Assert.IsFalse(actor.GetComponent<PyTimelinePresets>());
            Assert.IsTrue(PyPresetCreator.TrySave(director, source, path, out int slot, out error), error);
            Assert.AreEqual(1, slot);
            Assert.IsTrue(actor.GetComponent<PyTimelinePresets>());
            Undo.PerformUndo();
            Assert.IsFalse(actor.GetComponent<PyTimelinePresets>());
            Assert.IsTrue(AssetDatabase.LoadMainAssetAtPath(path));
        }

        [Test]
        public void ScrubbingAShapeSwitchesArtworkRestoresTheOriginalAndPreservesHiddenParts()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            MeshRenderer Part(PrimitiveType type, Transform parent)
            {
                var child = Spawn(GameObject.CreatePrimitive(type));
                child.transform.SetParent(parent, false);
                UnityEngine.Object.DestroyImmediate(child.GetComponent<Collider>());
                return child.GetComponent<MeshRenderer>();
            }
            var original = Part(PrimitiveType.Sphere, actor.transform);
            var small = Part(PrimitiveType.Cube, actor.transform);
            var hidden = Part(PrimitiveType.Cube, small.transform);
            hidden.forceRenderingOff = true;
            var palette = actor.GetComponent<PyTimelinePresets>();
            palette.Presets = new[] { Asset<PyBodyAsset>("Box") };
            palette.Visuals = new[] { original.transform, small.transform };
            Assert.IsNull(palette.VisualProblem());
            palette.RefreshVisuals();
            void Expect(bool box)
            {
                Assert.AreEqual(box, original.forceRenderingOff);
                Assert.AreEqual(!box, small.forceRenderingOff);
                Assert.IsTrue(hidden.forceRenderingOff);
                Assert.AreEqual(Vector3.one, small.transform.localScale);
                Assert.IsTrue(original.enabled && small.enabled);
            }
            Expect(false);
            Assert.IsTrue(PyPhysicsBlocks.TryAdd(director, Block<Py_Timeline_ShapeClip_TlData>(), 12, 20, 1,
                out _, out error), error);
            var cache = new PyPreviewCache(actor.GetComponentInParent<PyTimelineScene>(), director);
            AnimationMode.StartAnimationMode();
            try
            {
                cache.Seek(40, true, false);
                Expect(false);
                cache.Seek(31, true, false);
                Expect(true);
                cache.Seek(11, true, false);
                Expect(false);
                cache.Seek(12, true, false);
                Expect(true);
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                cache.Dispose();
            }
            Expect(false);
            palette.enabled = false;
            Assert.IsFalse(original.forceRenderingOff || small.forceRenderingOff);
            Assert.IsTrue(hidden.forceRenderingOff);
            palette.Visuals[1] = original.transform;
            StringAssert.Contains("share", palette.VisualProblem());
            palette.Visuals[1] = hidden.transform;
            StringAssert.Contains("direct child", palette.VisualProblem());
        }

        [Test]
        public void JointDefaultsRespectUnitsAndOnlyExposeWorkingControls()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            var servo = Block<Py_Timeline_JointServoClip_TlData>();
            Assert.IsFalse(PyPhysicsBlocks.Compatible(director, servo));
            var joint = actor.AddComponent<PyJointAuthoring>();
            joint.Kind = PyJointKind.BallSocket;
            Assert.IsFalse(PyPhysicsBlocks.Compatible(director, servo));
            joint.Kind = PyJointKind.Prismatic;
            Assert.IsTrue(PyPhysicsBlocks.Compatible(director, servo));
            Assert.AreEqual(0.5f, ((Py_Timeline_JointServoClip_TlData)servo.Create(director, 0)).Target);
            joint.Kind = PyJointKind.Hinge;
            Assert.AreEqual(30f, ((Py_Timeline_JointServoClip_TlData)servo.Create(director, 0)).Target);
        }

        [Test]
        public void PrimitiveCreatesAnImpulseAndAReversibleHierarchyWithoutReplacingAssets()
        {
            var reserved = Asset<PyBodyAsset>("Start Body");
            reserved.Mode = PyBodyMode.Static;
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            var collider = actor.GetComponent<SphereCollider>();
            actor.transform.position = new Vector3(1, 2, 3);
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            var root = actor.GetComponentInParent<PyTimelineScene>();
            Assert.IsTrue(root);
            Assert.AreEqual(test, root.gameObject.scene);
            Assert.IsTrue(AssetDatabase.Contains(root.GetComponent<PyWorldAuthoring>().Settings));
            Assert.AreSame(collider, actor.GetComponent<SphereCollider>());
            Assert.AreEqual(new Vector3(1, 2, 3), actor.transform.position);
            Assert.IsTrue(actor.GetComponent<PyTimelinePresets>());
            var body = actor.GetComponent<PyBodyAuthoring>().Body;
            Assert.AreEqual(PyShapeKind.Sphere, body.Shape);
            Assert.AreNotSame(reserved, body);
            Assert.AreEqual(PyBodyMode.Static, reserved.Mode);
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(Path);
            Assert.AreEqual(timeline, director.playableAsset);
            Assert.IsTrue(director.playOnAwake);
            Assert.AreEqual(TlProjectSettings.instance.TicksPerSecond, timeline.editorSettings.frameRate);
            Assert.IsInstanceOf<Py_Timeline_ImpulseClip_TlData>(Starter(timeline));
            Undo.PerformUndo();
            Assert.IsNull(actor.transform.parent);
            Assert.IsFalse(actor.GetComponent<PyBodyAuthoring>());
            Assert.IsFalse(actor.GetComponent<PlayableDirector>());
            Assert.AreSame(collider, actor.GetComponent<SphereCollider>());
            Assert.IsInstanceOf<Py_Timeline_ImpulseClip_TlData>(Starter(timeline));
            Undo.PerformRedo();
            Assert.AreEqual(timeline, actor.GetComponent<PlayableDirector>().playableAsset);
            Assert.AreEqual(body, actor.GetComponent<PyBodyAuthoring>().Body);
            Assert.IsTrue(actor.GetComponentInParent<PyTimelineScene>());
        }

        [Test]
        public void KinematicStarterMovesAnExistingBodyAndIncludesSiblingsInPreview()
        {
            var root = Spawn(new GameObject("Group"));
            var actor = Spawn(new GameObject("Lift"));
            actor.transform.SetParent(root.transform, false);
            actor.transform.position = Vector3.right * 2f;
            var original = Asset<PyBodyAsset>("Lift");
            original.Mode = PyBodyMode.Kinematic;
            actor.AddComponent<PyBodyAuthoring>().Body = original;
            var sibling = Spawn(new GameObject("Crate"));
            sibling.transform.SetParent(root.transform, false);
            sibling.transform.position = new Vector3(2f, 1.05f, 0f);
            sibling.AddComponent<PyBodyAuthoring>().Body = Asset<PyBodyAsset>("Crate");
            var emptyDirector = actor.AddComponent<PlayableDirector>();
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            Assert.AreSame(emptyDirector, director);
            Assert.AreSame(original, actor.GetComponent<PyBodyAuthoring>().Body);
            Assert.AreEqual(PyBodyMode.Kinematic, original.Mode);
            Assert.AreSame(root.transform, actor.transform.parent);
            Assert.AreSame(root.transform, sibling.transform.parent);
            var timeline = (TimelineAsset)director.playableAsset;
            Assert.IsInstanceOf<Py_Timeline_PlatformMoveClip_TlData>(Starter(timeline));
            using var preview = new PyTimelineSimulation(root.GetComponent<PyTimelineScene>(), director);
            Assert.AreEqual(2, preview.Actors.Length);
            var frames = new PyPreviewFrame[2];
            for (int step = 0; step < TlProjectSettings.instance.TicksPerSecond; step++) preview.Step(frames, 0);
            Assert.Greater(frames[preview.DirectorIndex].Position.x, 3f);
            Assert.AreEqual(2f, actor.transform.position.x);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void ControllerStarterMovesOnGroundWithoutAddingARigidBody(bool car, bool profile)
        {
            var world = Spawn(new GameObject("Course")).AddComponent<PyWorldAuthoring>();
            world.Settings = Asset<PyWorldAsset>("Course");
            var road = Spawn(new GameObject("Road")).AddComponent<PyBodyAuthoring>();
            road.transform.SetParent(world.transform, false);
            road.transform.position = Vector3.down * 0.5f;
            road.Body = Asset<PyBodyAsset>("Ground");
            road.Body.Mode = PyBodyMode.Static;
            road.Body.BoxSize = new Vector3(30, 1, 80);
            var actor = Spawn(new GameObject(car ? "Kart" : "Runner"));
            actor.transform.SetParent(world.transform, false);
            var origin = actor.transform.position = Vector3.up * (car ? 0.8f : 0.01f);
            if (car) actor.AddComponent<PyVehicleAuthoring>().Vehicle = Asset<PyVehicleAsset>("Car");
            else
            {
                var character = actor.AddComponent<PyCharacterAuthoring>();
                character.Character = Asset<PyCharacterAsset>("Runner");
                if (profile) character.Platformer = Asset<PyPlatformerAsset>("Profile");
            }
            var empty = actor.AddComponent<PlayableDirector>();
            empty.playOnAwake = false;
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            Assert.AreSame(empty, director);
            Assert.IsTrue(director.playOnAwake);
            Assert.IsFalse(actor.GetComponent<PyBodyAuthoring>());
            Assert.IsFalse(actor.GetComponent<PyTimelinePresets>());
            Assert.IsFalse(AssetDatabase.LoadAssetAtPath<PyBodyAsset>(folder + "/Start Body.asset"));
            var timeline = (TimelineAsset)director.playableAsset;
            var data = Starter(timeline);
            if (car) Assert.AreEqual(1f, ((Py_Timeline_AccelerationClip_TlData)data).Throttle);
            else Assert.AreEqual(1f, ((Py_Timeline_MovementClip_TlData)data).Forward);
            using (var simulation = new PyTimelineSimulation(world.GetComponent<PyTimelineScene>(), director))
            {
                Assert.AreEqual(2, simulation.Actors.Length);
                var frames = new PyPreviewFrame[2];
                for (int tick = 0; tick < TlProjectSettings.instance.TicksPerSecond; tick++) simulation.Step(frames, 0);
                Assert.Greater(frames[simulation.DirectorIndex].Position.z, 0.5f);
                Assert.AreEqual(origin, actor.transform.position);
            }
            Undo.PerformUndo();
            Assert.AreSame(empty, actor.GetComponent<PlayableDirector>());
            Assert.IsFalse(empty.playableAsset);
            Assert.IsFalse(empty.playOnAwake);
            Assert.IsFalse(world.GetComponent<PyTimelineScene>());
            Assert.AreSame(world.transform, actor.transform.parent);
            Undo.PerformRedo();
            Assert.AreEqual(timeline, empty.playableAsset);
            Assert.IsTrue(empty.playOnAwake);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ControllerPrefabKeepsItsVisualHierarchyAndAssetAcrossUndo(bool car)
        {
            var prototype = Spawn(new GameObject("Actor"));
            var pivot = Spawn(new GameObject("Visual")).transform;
            pivot.SetParent(prototype.transform, false);
            var mesh = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cylinder)).transform;
            mesh.SetParent(pivot, false);
            mesh.localPosition = Vector3.up;
            if (car)
            {
                prototype.AddComponent<PyVehicleAuthoring>().Vehicle = Asset<PyVehicleAsset>("Vehicle");
                prototype.AddComponent<PyWheelVisuals>().Hubs = new[] { pivot, null, null, null };
            }
            else prototype.AddComponent<PyCharacterAuthoring>().Character = Asset<PyCharacterAsset>("Character");
            var prefab = PrefabUtility.SaveAsPrefabAsset(prototype, folder + "/Actor.prefab");
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, test);
            var child = actor.transform.GetChild(0);
            actor.transform.position = new Vector3(2, 3, 4);
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            Assert.IsTrue(actor.GetComponentInParent<PyTimelineScene>());
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(actor));
            Assert.AreSame(actor.transform, child.parent);
            Assert.AreEqual(Vector3.up, child.GetChild(0).localPosition);
            Assert.IsFalse(actor.GetComponentInChildren<PyBodyAuthoring>());
            Assert.IsFalse(actor.GetComponent<PyTimelinePresets>());
            Assert.IsFalse(prefab.GetComponent<PlayableDirector>());
            Assert.IsFalse(prefab.GetComponent<PyWorldAuthoring>());
            if (car)
            {
                Assert.AreSame(child, actor.GetComponent<PyWheelVisuals>().Hubs[0]);
                Assert.AreSame(prefab.GetComponent<PyVehicleAuthoring>().Vehicle, actor.GetComponent<PyVehicleAuthoring>().Vehicle);
            }
            else Assert.AreSame(prefab.GetComponent<PyCharacterAuthoring>().Character, actor.GetComponent<PyCharacterAuthoring>().Character);
            var asset = director.playableAsset;
            Undo.PerformUndo();
            Assert.IsNull(actor.transform.parent);
            Assert.IsFalse(actor.GetComponent<PlayableDirector>());
            Assert.AreSame(actor.transform, child.parent);
            Assert.AreEqual(new Vector3(2, 3, 4), actor.transform.position);
            Undo.PerformRedo();
            Assert.AreSame(asset, actor.GetComponent<PlayableDirector>().playableAsset);
            Assert.AreSame(actor.transform, child.parent);
            Assert.IsFalse(prefab.GetComponent<PlayableDirector>());
        }

        [Test]
        public void RejectsIncompleteAndConflictingControllersBeforeCreatingAssets()
        {
            void Reject(GameObject target, string reason)
            {
                Assert.IsFalse(PyTimelineSetup.TryCreate(target, Path, out _, out var error));
                StringAssert.Contains(reason, error);
                Assert.IsFalse(AssetDatabase.LoadMainAssetAtPath(Path));
                Assert.IsFalse(AssetDatabase.LoadMainAssetAtPath(folder + "/Start World Settings.asset"));
                Assert.IsFalse(target.GetComponent<PlayableDirector>());
                Assert.IsNull(target.transform.parent);
            }

            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            var runner = actor.AddComponent<PyCharacterAuthoring>();
            Reject(actor, "Character asset");
            runner.Character = Asset<PyCharacterAsset>("Runner");
            runner.enabled = false;
            Reject(actor, "Enable");
            runner.enabled = true;
            runner.Character.Radius = 0f;
            Reject(actor, "radius");
            runner.Character.Radius = 0.5f;
            actor.AddComponent<PyVehicleAuthoring>();
            Reject(actor, "only one");
            var vehicle = Spawn(new GameObject("Car")).AddComponent<PyVehicleAuthoring>();
            Reject(vehicle.gameObject, "Vehicle asset");
            var car = vehicle.Vehicle = Asset<PyVehicleAsset>("Car");
            var gears = car.ForwardGears;
            car.ForwardGears = Array.Empty<float>();
            Reject(vehicle.gameObject, "forward gears");
            car.ForwardGears = gears;
            var wheels = car.Wheels;
            car.Wheels = Array.Empty<PyWheelPlacement>();
            Reject(vehicle.gameObject, "wheels");
            car.Wheels = wheels;
            var visuals = vehicle.gameObject.AddComponent<PyWheelVisuals>();
            visuals.Hubs = Array.Empty<Transform>();
            Reject(vehicle.gameObject, "hub slots");
            visuals.enabled = false;
            var child = Spawn(new GameObject("Nested actor"));
            child.transform.SetParent(vehicle.transform, false);
            child.AddComponent<PyBodyAuthoring>();
            Reject(vehicle.gameObject, "visual children");
            vehicle.gameObject.AddComponent<PyBodyAuthoring>();
            Reject(vehicle.gameObject, "only one");
            vehicle.gameObject.AddComponent<PyContactCueAuthoring>().Sensor = Asset<PyBodyAsset>("Sensor");
            Reject(vehicle.gameObject, "Sensor");
        }

        [Test]
        public void ExistingWorldAndPrefabAssetStayIntact()
        {
            var root = Spawn(new GameObject("Existing world"));
            var world = root.AddComponent<PyWorldAuthoring>();
            var settings = world.Settings = Asset<PyWorldAsset>("Settings");
            var prototype = Spawn(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            var prefab = PrefabUtility.SaveAsPrefabAsset(prototype, folder + "/Actor.prefab");
            StringAssert.Contains("prefab instance", PyTimelineSetup.BlockedReason(prefab));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, test);
            StringAssert.Contains("Existing world", PyTimelineSetup.BlockedReason(instance));
            instance.transform.SetParent(root.transform);
            Assert.IsTrue(PyTimelineSetup.TryCreate(instance, Path, out var director, out var error), error);
            Assert.IsTrue(director);
            Assert.AreSame(root.transform, instance.transform.parent);
            Assert.AreSame(settings, world.Settings);
            Assert.IsTrue(root.GetComponent<PyTimelineScene>());
            Assert.IsFalse(prefab.GetComponent<PyBodyAuthoring>());
            Assert.IsFalse(prefab.GetComponent<PlayableDirector>());
            Assert.AreEqual(PyShapeKind.Capsule, instance.GetComponent<PyBodyAuthoring>().Body.Shape);
        }

        [Test]
        public void RefusesExistingDirectorsOccupiedPathsStaticBodiesAndSubSceneHostsBeforeEdits()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var priorTimeline = TlTimelines.CreateAsset();
            AssetDatabase.CreateAsset(priorTimeline, Path);
            Assert.IsFalse(PyTimelineSetup.TryCreate(actor, Path, out _, out var error));
            StringAssert.Contains("unused", error);
            Assert.IsFalse(actor.GetComponent<PyBodyAuthoring>());
            var director = actor.AddComponent<PlayableDirector>();
            director.playableAsset = priorTimeline;
            Assert.IsFalse(PyTimelineSetup.TryCreate(actor, folder + "/Other.playable", out _, out error));
            StringAssert.Contains("existing Timeline", error);
            Assert.AreSame(priorTimeline, director.playableAsset);
            Assert.IsEmpty(priorTimeline.GetOutputTracks());
            Assert.IsNull(actor.transform.parent);
            var body = Spawn(new GameObject("Floor")).AddComponent<PyBodyAuthoring>();
            body.Body = Asset<PyBodyAsset>("Ground");
            body.Body.Mode = PyBodyMode.Static;
            StringAssert.Contains("Static", PyTimelineSetup.BlockedReason(body.gameObject));
            var subScene = Spawn(new GameObject("SubScene"));
            subScene.SetActive(false);
            subScene.AddComponent<SubScene>();
            StringAssert.Contains("Open the SubScene", PyTimelineSetup.BlockedReason(subScene));
        }

        static void Add(TimelineAsset timeline, TlClipData data)
        {
            var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            ((TlClip)clip.asset).Data = data;
        }

        [Test]
        public void PresetWarningsNameTheClipAndRespectZeroAndOneBasedSlots()
        {
            var actor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            Assert.IsTrue(PyTimelineSetup.TryCreate(actor, Path, out var director, out var error), error);
            var palette = actor.GetComponent<PyTimelinePresets>();
            var first = Asset<PyBodyAsset>("First");
            palette.Presets = new[] { first, null };
            var timeline = (TimelineAsset)director.playableAsset;
            Add(timeline, new Py_Timeline_ColliderClip_TlData { Preset = 0 });
            Add(timeline, new Py_Timeline_ShapeClip_TlData { Preset = 1 });
            Add(timeline, new Py_Timeline_SurfaceClip_TlData { Preset = 2 });
            var other = TlTimelines.CreateAsset();
            AssetDatabase.CreateAsset(other, folder + "/Other.playable");
            Add(other, new Py_Timeline_LayersClip_TlData { Preset = -1 });
            Add(other, new Py_Timeline_ColliderClip_TlData { Preset = 3 });
            var extra = actor.AddComponent<TlAlsoPlays>();
            extra.Timelines.Add(other);
            extra.PlayOnAwake.Add(other);
            var issues = PyTimelinePresetsInspector.Warnings(palette).ToArray();
            Assert.AreEqual(4, issues.Length);
            var text = string.Join("\n", issues);
            StringAssert.Contains("Preset 2 is empty", text);
            StringAssert.Contains("Physics/Surface", text);
            StringAssert.Contains("Physics/Layers", text);
            StringAssert.Contains("preset -1", text);
            StringAssert.Contains("preset 3", text);
            StringAssert.DoesNotContain("Physics/Shape", text);
            extra.Timelines.Clear();
            extra.PlayOnAwake.Clear();
            palette.Presets[1] = first;
            Assert.IsEmpty(PyTimelinePresetsInspector.Warnings(palette));
        }
    }
}
