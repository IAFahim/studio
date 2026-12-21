using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Studio.AnimationLab.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    public static class StudioCrowdMesh
    {
        public static void Prepare(IEnumerable<StudioDemo> demos)
        {
            foreach (var demo in demos)
                if (demo.Package == "com.sa.unity" && demo.Title == "Showcase and Crowd" && demo.Imported)
                {
                    Prepare(demo.Folder);
                    AnimationStageBuilder.Build();
                }
        }

        static void Prepare(string folder)
        {
            var path = folder + "/Showcase Characters.unity";
            if (!File.Exists(path) || SceneManager.GetSceneByPath(path).isLoaded) return;
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/Showcase Character.prefab");
            if (original == null) return;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var spawner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .FirstOrDefault(component => component != null && component.GetType().Name == "CrowdAuthoring");
                if (spawner == null) return;
                using var serialized = new SerializedObject(spawner);
                var prefab = serialized.FindProperty("Prefab");
                if (prefab == null || prefab.objectReferenceValue != original) return;
                var variant = CrowdVariant(folder, original);
                if (variant == null) return;
                prefab.objectReferenceValue = variant;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException($"Could not save {path}.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static GameObject CrowdVariant(string folder, GameObject original)
        {
            var prefabPath = folder + "/Studio Crowd.prefab";
            var meshPath = folder + "/Studio Crowd.asset";
            if (File.Exists(prefabPath) || File.Exists(meshPath)) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(original);
            try
            {
                var filter = instance.GetComponentInChildren<MeshFilter>(true);
                if (filter == null || filter.sharedMesh == null || filter.sharedMesh.lodCount > 1) return null;
                var source = filter.sharedMesh;
                if (AssetDatabase.GetAssetPath(source) != "Packages/com.humanoid.clips/Models/Mannequin_F.fbx") return null;
                var mesh = BackgroundMesh(source);
                AssetDatabase.CreateAsset(mesh, meshPath);
                filter.sharedMesh = mesh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                var variant = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                if (variant == null) throw new IOException($"Could not save {prefabPath}.");
                Debug.Log($"Studio crowd uses {mesh.vertexCount} vertices and {mesh.bindposes.Length} bones per character.");
                return variant;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        internal static Mesh BackgroundMesh(Mesh source)
        {
            var levels = UnityEngine.Object.Instantiate(source);
            try
            {
                MeshLodUtility.GenerateMeshLods(levels, 4);
                if (levels.lodCount < 2 || levels.vertexCount != source.vertexCount)
                    throw new InvalidOperationException("Could not generate detail levels for the crowd.");
                var parts = Enumerable.Range(0, levels.subMeshCount)
                    .Select(part => levels.GetIndices(part, levels.lodCount - 1, true)).ToArray();
                var used = parts.SelectMany(part => part).Distinct().ToArray();
                var remap = new int[levels.vertexCount];
                for (int i = 0; i < used.Length; i++) remap[used[i]] = i;

                T[] Gather<T>(T[] values) => used.Select(index => values[index]).ToArray();
                var mesh = new Mesh
                {
                    name = "Studio Crowd",
                    vertices = Gather(levels.vertices),
                    normals = Gather(levels.normals),
                    tangents = Gather(levels.tangents),
                    uv = Gather(levels.uv),
                    bindposes = levels.bindposes,
                    boneWeights = Gather(levels.boneWeights),
                    subMeshCount = parts.Length
                };
                for (int i = 0; i < parts.Length; i++)
                    mesh.SetTriangles(parts[i].Select(index => remap[index]).ToArray(), i, false);
                mesh.bounds = source.bounds;
                return mesh;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(levels);
            }
        }
    }
}
