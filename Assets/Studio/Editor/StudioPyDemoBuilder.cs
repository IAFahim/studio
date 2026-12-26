using System;
using System.IO;
using Studio.Authoring;
using Studio.PyDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    /// <summary>Writes the py demo scene: a tower, a pyramid, balls on a ramp and capsules, all stepped by py.</summary>
    public static class StudioPyDemoBuilder
    {
        public const string Folder = "Assets/PyDemo";
        public const string ScenePath = Folder + "/Py Demo.unity";
        public const string BuildMenu = "Studio/Build Py Demo";
        const string RebuildMenu = "Studio/Rebuild Py Demo...";
        const string ReadmePath = Folder + "/README.md";

        const string Readme =
            "# Py Demo\n\n" +
            "py steps every body in this scene: a tower and a pyramid of boxes, balls rolling down a ramp, and falling capsules. " +
            "Click a body to push it. Rewind puts every body back and replays the recorded pushes, and the panel shows that each replayed tick gives the same bits.\n\n" +
            "Every object with a Py Body component under the Py Demo object is in the py world. Its shape is sized by the object's scale; " +
            "a Mass of 0 makes it static. Duplicate bodies, move them or change their mass, friction and bounce, then press Play.\n\n" +
            "Studio > Rebuild Py Demo... writes the scene again (this folder is generated and not committed).\n";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 22)]
        public static void Build() => Open(false);

        [MenuItem(BuildMenu, true)]
        static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !DemoScenes.HasDemo;

        [MenuItem(RebuildMenu, priority = 23)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Py Demo?",
                "This replaces the generated scene and its scene edits.\n\n" + ScenePath,
                "Rebuild", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        [MenuItem(RebuildMenu, true)]
        static bool CanRebuild() => CanBuild() && IsBuilt;

        public static void Open(bool play)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                if (IsBuilt) EditorSceneManager.OpenScene(ScenePath);
                else BuildScene();
            }
            if (play) EditorApplication.EnterPlaymode();
        }

        /// <summary>Builds the scene when it is missing, and leaves it open. Set Up All Demos calls it.</summary>
        internal static void BuildMissing()
        {
            if (!IsBuilt) BuildScene();
        }

        static void BuildScene()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(Folder));
            File.WriteAllText(ReadmePath, Readme);
            AssetDatabase.ImportAsset(ReadmePath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<Camera>(out var camera)) FrameCamera(camera);

            var demo = new GameObject("Py Demo").AddComponent<StudioPyDemo>().transform;
            var ground = LoadOrCreateMaterial("Ground", new Color(0.32f, 0.34f, 0.38f));
            var ramp = LoadOrCreateMaterial("Ramp", new Color(0.55f, 0.58f, 0.64f));
            var box = LoadOrCreateMaterial("Box", new Color(0.95f, 0.55f, 0.2f));
            var ball = LoadOrCreateMaterial("Ball", new Color(0.25f, 0.6f, 0.95f));
            var capsule = LoadOrCreateMaterial("Capsule", new Color(0.55f, 0.85f, 0.4f));

            AddBody(demo, "Ground", PrimitiveType.Cube, StudioPyShape.Box, new Vector3(0f, -0.5f, 0f), Quaternion.identity, new Vector3(30f, 1f, 30f), 0f, ground);
            AddBody(demo, "Ramp", PrimitiveType.Cube, StudioPyShape.Box, new Vector3(-7f, 1.6f, 0f), Quaternion.Euler(0f, 0f, -18f), new Vector3(8f, 0.4f, 4f), 0f, ramp);

            var tower = new GameObject("Tower").transform;
            tower.SetParent(demo, false);
            for (var y = 0; y < 8; y++)
                for (var x = 0; x < 3; x++)
                    for (var z = 0; z < 3; z++)
                        AddBody(tower, "Box " + (y * 9 + x * 3 + z), PrimitiveType.Cube, StudioPyShape.Box,
                            new Vector3(4f + x * 1.02f, 0.45f + y * 0.92f, -1f + z * 1.02f), Quaternion.identity, Vector3.one * 0.9f, 1f, box);

            var pyramid = new GameObject("Pyramid").transform;
            pyramid.SetParent(demo, false);
            var count = 0;
            for (var row = 0; row < 7; row++)
                for (var i = 0; i < 7 - row; i++)
                    AddBody(pyramid, "Box " + count++, PrimitiveType.Cube, StudioPyShape.Box,
                        new Vector3(-3f + i * 1.02f + row * 0.51f, 0.5f + row * 1.0f, 5f), Quaternion.identity, Vector3.one, 1f, box);

            var balls = new GameObject("Balls").transform;
            balls.SetParent(demo, false);
            for (var i = 0; i < 12; i++)
                AddBody(balls, "Ball " + i, PrimitiveType.Sphere, StudioPyShape.Sphere,
                    new Vector3(-10f + (i % 3) * 1.1f, 5f + (i / 3) * 1.3f, -1.1f + (i % 4) * 0.75f), Quaternion.identity, Vector3.one * 0.8f, 2f, ball, restitution: 0.3f);

            var capsules = new GameObject("Capsules").transform;
            capsules.SetParent(demo, false);
            for (var i = 0; i < 6; i++)
                AddBody(capsules, "Capsule " + i, PrimitiveType.Capsule, StudioPyShape.Capsule,
                    new Vector3(3.5f + (i % 3) * 1.2f, 11f + i * 1.5f, -0.5f + (i % 2)), Quaternion.Euler(0f, i * 30f, 80f), new Vector3(0.6f, 0.7f, 0.6f), 1.5f, capsule);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath + ".");
        }

        static void AddBody(Transform parent, string name, PrimitiveType primitive, StudioPyShape shape, Vector3 position, Quaternion rotation,
            Vector3 scale, float mass, Material material, float restitution = 0f)
        {
            var body = GameObject.CreatePrimitive(primitive);
            body.name = name;
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(parent, false);
            body.transform.SetPositionAndRotation(position, rotation);
            body.transform.localScale = scale;
            body.GetComponent<MeshRenderer>().sharedMaterial = material;
            var py = body.AddComponent<StudioPyBody>();
            py.Shape = shape;
            py.Mass = mass;
            py.Restitution = restitution;
        }

        static Material LoadOrCreateMaterial(string name, Color color)
        {
            var path = Folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var material = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial) { name = name, color = color };
            Object.DestroyImmediate(probe);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void FrameCamera(Camera camera)
        {
            camera.transform.position = new Vector3(0f, 10f, -20f);
            camera.transform.LookAt(new Vector3(0f, 2f, 1f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.075f, 0.082f, 0.098f);
        }
    }
}
