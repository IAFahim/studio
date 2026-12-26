using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using NUnit.Framework;
using Sv.Columns.Entities;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Studio.TimelineSv.Tests
{
    public sealed class GuardBindingTests
    {
        static (Scene Scene, bool Dirty)[] OpenScenes() =>
            Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Select(scene => (scene, scene.isDirty)).ToArray();

        [Test]
        public void SelectedDirectorAndWorldMatchThePortableGuardSample()
        {
            var sample = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "eng", "Binding.Tests"));
            var previous = Selection.objects;
            var previousActive = Selection.activeObject;
            int? selectionGroup = null;
            var directory = Directory.CreateTempSubdirectory("StudioGuard");
            var active = SceneManager.GetActiveScene();
            var initial = OpenScenes();
            var actors = new List<GameObject>(3);
            var scene = EditorSceneManager.NewPreviewScene();
            TimelineAsset guard = null;
            TextAsset pack = null;
            TlTrack track = null;
            TlClip asset = null;
            try
            {
                GameObject Actor(string name)
                {
                    var actor = new GameObject(name);
                    actors.Add(actor);
                    SceneManager.MoveGameObjectToScene(actor, scene);
                    Assert.AreEqual(scene, actor.scene, name);
                    return actor;
                }

                guard = ScriptableObject.CreateInstance<TimelineAsset>();
                guard.hideFlags = HideFlags.HideAndDontSave;
                guard.name = "guard";
                track = guard.CreateTrack<TlTrack>(null, "Immunity");
                track.Template = new Combat_ImmunityClip_TlData();
                var clip = track.CreateClip<TlClip>();
                asset = (TlClip)clip.asset;
                clip.displayName = "Guard";
                const uint rate = 60;
                guard.editorSettings.frameRate = rate;
                Assert.AreEqual(rate, TlProjectSettings.instance.TicksPerSecond);
                clip.start = 2.0 / rate;
                clip.duration = 2.0 / rate;
                var data = (Combat_ImmunityClip_TlData)asset.Data;
                data.ChannelMask = 1;

                var player = Actor("Player");
                var director = player.AddComponent<PlayableDirector>();
                director.playableAsset = guard;
                director.playOnAwake = true;
                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                selectionGroup = Undo.GetCurrentGroup();
                Selection.activeGameObject = player;
                Assert.IsTrue(TlExport.CanExport);
                var tl = directory.CreateSubdirectory("tl").FullName;
                TlExport.Write(tl);

                var world = Actor("Arena").AddComponent<ColumnsWorldAuthoring>();
                pack = new TextAsset(File.ReadAllText(Path.Combine(sample, "pack.json")));
                world.Pack = pack;
                world.Capacity = 64;
                var hero = player.AddComponent<ColumnsEntityAuthoring>();
                hero.World = world;
                hero.Template = "Hero";
                hero.Lanes = new[] { new ColumnsEntityAuthoring.LaneOverride { Lane = "Health", Value = 80 } };
                var ally = Actor("Ally").AddComponent<ColumnsEntityAuthoring>();
                ally.World = world;
                ally.Template = "Hero";
                Selection.activeGameObject = world.gameObject;
                Assert.IsTrue(ColumnsJsonExport.CanExport);
                var sv = directory.CreateSubdirectory("sv").FullName;
                ColumnsJsonExport.Write(sv);

                void Check(string folder, params string[] files)
                {
                    CollectionAssert.AreEquivalent(files, Directory.GetFileSystemEntries(folder).Select(Path.GetFileName));
                    foreach (var file in files)
                    {
                        var expected = JsonNode.Parse(File.ReadAllText(Path.Combine(sample, file)));
                        var exported = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, file)));
                        Assert.IsTrue(JsonNode.DeepEquals(expected, exported), file + " differs from the .NET sample:\n" + exported);
                    }
                }

                Check(tl, "tl.project.json", "guard.json", "export.scene.json");
                Check(sv, "pack.json", "initial.json");
                foreach (var actor in actors) Assert.AreEqual(scene, actor.scene, actor.name);
            }
            finally
            {
                try
                {
                    if (selectionGroup.HasValue)
                    {
                        Selection.activeObject = previousActive;
                        if (previous.Length > 1) Selection.objects = previous;
                        Undo.FlushUndoRecordObjects();
                        Undo.RevertAllDownToGroup(selectionGroup.Value);
                    }
                }
                finally
                {
                    for (int i = actors.Count - 1; i >= 0; i--)
                    {
                        if (actors[i]) Object.DestroyImmediate(actors[i]);
                    }
                    EditorSceneManager.ClosePreviewScene(scene);
                    Object.DestroyImmediate(pack);
                    if (asset) Undo.ClearUndo(asset);
                    Object.DestroyImmediate(asset);
                    if (track) Undo.ClearUndo(track);
                    Object.DestroyImmediate(track);
                    if (guard) Undo.ClearUndo(guard);
                    Object.DestroyImmediate(guard);
                    directory.Delete(true);
                }
            }
            CollectionAssert.AreEquivalent(previous, Selection.objects);
            Assert.AreEqual(previousActive, Selection.activeObject);
            Assert.IsFalse(scene.IsValid());
            Assert.IsTrue(actors.All(actor => actor == null));
            Assert.AreEqual(active, SceneManager.GetActiveScene());
            CollectionAssert.AreEqual(initial, OpenScenes());
        }
    }
}
