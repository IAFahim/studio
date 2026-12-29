using System;
using System.IO;
using System.Linq;
using Frent.Native.UnityBridge.EntitiesEditor;
using NUnit.Framework;
using Unity.Entities;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct CheckValue : IComponentData { public int Code; }

public class OwnFileBaker : Baker<OwnFileAuthoring>
{
    public override void Bake(OwnFileAuthoring authoring) => AddComponent(GetEntity(TransformUsageFlags.None), new CheckValue { Code = authoring.Code });
}

namespace ExporterCheckSpace
{
    public class LooseAuthoring : MonoBehaviour { public int Code; }

    public class LooseBaker : Baker<LooseAuthoring>
    {
        public override void Bake(LooseAuthoring authoring) => AddComponent(GetEntity(TransformUsageFlags.None), new CheckValue { Code = authoring.Code });
    }

    public class Holder
    {
        public class NestedAuthoring : MonoBehaviour { public int Code; }

        public class NestedBaker : Baker<NestedAuthoring>
        {
            public override void Bake(NestedAuthoring authoring) => AddComponent(GetEntity(TransformUsageFlags.None), new CheckValue { Code = authoring.Code });
        }
    }
}

public class ExporterCheckTests
{
    public class NestedAuthoring : MonoBehaviour { public int Code; }

    public class NestedBaker : Baker<NestedAuthoring>
    {
        public override void Bake(NestedAuthoring authoring) => AddComponent(GetEntity(TransformUsageFlags.None), new CheckValue { Code = authoring.Code });
    }

    [Test]
    public void ComponentFromItsOwnFile() => Look<OwnFileAuthoring>("own-file", c => c.Code = 456);

    [Test]
    public void ComponentNestedInATestClass() => Look<NestedAuthoring>("nested", c => c.Code = 456);

    [Test]
    public void ComponentNestedInATestClassInANamespace() => Look<ExporterCheckSpace.Holder.NestedAuthoring>("nested-namespace", c => c.Code = 456);

    [Test]
    public void ComponentInANamespaceBesideTheTests() => Look<ExporterCheckSpace.LooseAuthoring>("loose-namespace", c => c.Code = 456);

    [Test]
    public void ComponentNestedInATestClassImportedAgain() => Look<NestedAuthoring>("nested-import", c => c.Code = 456, true);

    [Test]
    public void Exporter_CountLostComponents()
    {
        Count<OwnFileAuthoring>("own-file", c => c.Code = 456);
        Count<ExporterCheckSpace.LooseAuthoring>("loose-namespace", c => c.Code = 456);
        Count<NestedAuthoring>("nested", c => c.Code = 456);
        Count<ExporterCheckSpace.Holder.NestedAuthoring>("nested-namespace", c => c.Code = 456);
        Count<OwnFileAuthoring>("own-file again", c => c.Code = 456);
    }

    static void Count<T>(string name, Action<T> fill) where T : MonoBehaviour
    {
        const string folder = "Assets/_ExporterCountTemp";
        string path = folder + "/Child.unity";
        int lost = 0, exported = 0;
        const int rounds = 30;
        for (int i = 0; i < rounds; i++)
        {
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "_ExporterCountTemp");
            Scene child = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Hero");
            fill(go.AddComponent<T>());
            SceneManager.MoveGameObjectToScene(go, child);
            EditorSceneManager.SaveScene(child, path);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Scene parent = EditorSceneManager.NewPreviewScene();
            var container = new GameObject("Sub");
            container.AddComponent<SubScene>().SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SceneManager.MoveGameObjectToScene(container, parent);
            if (System.Text.Encoding.UTF8.GetString(FrentSceneExporter.ExportSceneToBytes(parent)).Contains("CheckValue")) exported++;
            EditorSceneManager.ClosePreviewScene(parent);
            Scene preview = EditorSceneManager.OpenPreviewScene(path);
            if (preview.GetRootGameObjects().Any(r => r.GetComponents<Component>().Any(c => c == null))) lost++;
            EditorSceneManager.ClosePreviewScene(preview);
            AssetDatabase.DeleteAsset(folder);
        }
        Debug.Log($"EXPORTER count {name}: of {rounds} rounds, Unity lost the component in {lost}, the exporter wrote it in {exported}");
    }

    static void Look<T>(string name, Action<T> fill, bool import = false) where T : MonoBehaviour
    {
        const string folder = "Assets/_ExporterCheckTemp";
        string path = folder + "/Child.unity";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "_ExporterCheckTemp");
        Scene preview = default, parent = default;
        try
        {
            Scene child = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Hero");
            fill(go.AddComponent<T>());
            SceneManager.MoveGameObjectToScene(go, child);
            EditorSceneManager.SaveScene(child, path);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string line in File.ReadAllLines(path).Where(l => l.Contains("m_Script") || l.Contains("ClassIdentifier") || l.Contains("Code:") || l.Contains("m_ClassName") || l.Contains("m_Namespace") || l.Contains("m_AssemblyName")))
                Debug.Log($"EXPORTER {name} saved: {line.Trim()}");

            if (import) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            preview = EditorSceneManager.OpenPreviewScene(path);
            foreach (GameObject root in preview.GetRootGameObjects())
                Debug.Log($"EXPORTER {name} reopened: {root.name} holds {string.Join(", ", root.GetComponents<Component>().Select(c => c == null ? "MISSING" : c.GetType().Name))}");
            Bake(name + " reopened scene", preview.GetRootGameObjects());
            EditorSceneManager.ClosePreviewScene(preview);
            preview = default;

            parent = EditorSceneManager.NewPreviewScene();
            var container = new GameObject("Sub");
            var sub = container.AddComponent<SubScene>();
            sub.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SceneManager.MoveGameObjectToScene(container, parent);
            Debug.Log($"EXPORTER {name} sub scene: asset {sub.SceneAsset != null}, path '{sub.EditableScenePath}', editing valid {sub.EditingScene.IsValid()} loaded {sub.EditingScene.isLoaded}");
            byte[] bytes = FrentSceneExporter.ExportSceneToBytes(parent);
            Debug.Log($"EXPORTER {name} export: types {BitConverter.ToInt32(bytes, 8)} blobs {BitConverter.ToInt32(bytes, 12)} chunks {BitConverter.ToInt32(bytes, 24)} entities {BitConverter.ToInt32(bytes, 28)} hasValue {System.Text.Encoding.UTF8.GetString(bytes).Contains("CheckValue")}");
        }
        finally
        {
            if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            if (parent.IsValid()) EditorSceneManager.ClosePreviewScene(parent);
            AssetDatabase.DeleteAsset(folder);
        }
    }

    static void Bake(string name, GameObject[] roots)
    {
        var store = new BlobAssetStore(16);
        using (var world = new World("ExporterCheck"))
        {
            FrentSceneExporter.BakeGameObjectsIntoWorld(world, roots, store);
            using (EntityQuery all = world.EntityManager.CreateEntityQuery(new EntityQueryDesc { Options = EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities }))
            using (EntityQuery value = world.EntityManager.CreateEntityQuery(typeof(CheckValue)))
                Debug.Log($"EXPORTER {name}: {all.CalculateEntityCount()} entities, {value.CalculateEntityCount()} with the value");
        }
        store.Dispose();
    }
}
