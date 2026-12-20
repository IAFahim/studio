using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using SA;
using SA.Editor;
using SA.Layers;
using SA.Layers.Editor;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using MotionWeights = SA.Animation.MotionDatabaseWeights;

[assembly: InternalsVisibleTo("Studio.MotionMatching.Tests")]

namespace Studio.MotionMatching.Editor
{
    public static class StudioMotionMatchingBuilder
    {
        public const string Folder = "Assets/Motion Matching Demo";
        public const string ScenePath = Folder + "/Motion Matching Demo.unity";
        public const string BuildMenu = "Studio/Build Motion Matching Demo";
        const string RestoreWeightsMenu = "Studio/Restore Motion Matching Demo Weights...";
        const string CharacterScenePath = Folder + "/Motion Matching Character.unity";
        const string CharacterPrefabPath = Folder + "/Motion Matching Character.prefab";
        const string DatabasePath = Folder + "/Motion Database.asset";
        const string WalkProgramPath = Folder + "/Walk Program.asset";
        const string ReadmePath = Folder + "/README.md";
        const string HumanoidModels = "Packages/com.humanoid.clips/Models/";

        static readonly (string clipName, float metresPerSecond)[] FirstDatabase =
        {
            ("Idle_Loop", 0f), ("Walk_Loop", 1.4f), ("Jog_Fwd_Loop", 3.2f), ("Sprint_Loop", 5.5f),
        };

        static readonly (float metresPerSecond, float seconds)[] FirstWalkProgram =
        {
            (0f, 2f), (1.4f, 3f), (3.2f, 3f), (5.5f, 3f), (3.2f, 2f), (1.4f, 2f),
        };

        public static bool IsBuilt => File.Exists(ScenePath);

        internal static MotionWeights WalkProgramWeights
        {
            get
            {
                var weights = MotionWeights.Default;
                weights.TrajectoryPosition = 3f;
                weights.FootPosition = 0.5f;
                weights.FootVelocity = 0.5f;
                return weights;
            }
        }

        [MenuItem(BuildMenu, priority = 22)]
        static void BuildAndOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildMissing();
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Studio/Enable Motion Matching Foot Lock", priority = 24)]
        public static void EnableFootLock()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildMissing();
            using (var prefab = new PrefabUtility.EditPrefabContentsScope(CharacterPrefabPath))
            {
                var layered = prefab.prefabContentsRoot.GetComponentInChildren<LayeredCharacterAuthoring>(true);
                ConfigureFootLock(layered);
            }
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var camera = Camera.main;
            if (camera.GetComponent<StudioFootContacts>() != null) return;
            camera.gameObject.AddComponent<StudioFootContacts>();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + ScenePath + ".");
        }

        static void ConfigureFootLock(LayeredCharacterAuthoring layered)
        {
            layered.GetComponent<RigAuthoring>().Engine = Engine.Cpu;
            layered.EnableFootLock = true;
            var defaults = SA.Animation.FootLockParams.Default;
            if (layered.FootLock.SpeedLockThreshold == defaults.SpeedLockThreshold)
                layered.FootLock.SpeedLockThreshold = 0.55f;
        }

        [MenuItem(RestoreWeightsMenu, true)]
        static bool CanRestoreWeights() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            AssetDatabase.LoadAssetAtPath<MotionDatabaseAsset>(DatabasePath) != null;

        [MenuItem(RestoreWeightsMenu, priority = 23)]
        static void RestoreWeights()
        {
            var database = AssetDatabase.LoadAssetAtPath<MotionDatabaseAsset>(DatabasePath);
            if (database == null || EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorUtility.DisplayDialog("Restore demo matching weights", "Restore the weights that make the mannequin follow the Walk Program's requested speeds?", "Restore Weights", "Cancel"))
                return;

            Undo.RecordObject(database, "Restore Motion Matching Demo Weights");
            database.Weights = WalkProgramWeights;
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);
            Debug.Log("Restored the demo's motion matching weights on " + database.name + ".", database);
        }

        public static void BuildMissing()
        {
            if (IsBuilt)
                return;
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", Path.GetFileName(Folder));
            var character = LoadOrMakeCharacterPrefab();
            var characterScene = LoadOrMakeCharacterScene(character);
            MakeDemoScene(characterScene);
            WriteReadmeIfMissing();
            AssetDatabase.SaveAssets();
        }

        static GameObject LoadOrMakeCharacterPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefabPath);
            if (existing != null)
                return existing;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidModels + "Mannequin_F.fbx");
            var clipLibraries = new[] { "UAL1_Standard.fbx", "UAL2_Standard.fbx" }
                .Select(file => AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidModels + file)).ToArray();
            if (model == null || clipLibraries.Any(library => library == null))
                throw new InvalidOperationException("The motion matching demo needs the com.humanoid.clips package (Mannequin_F, UAL1_Standard and UAL2_Standard in " + HumanoidModels + ").");

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                instance.name = "Motion Matching Character";
                var layered = LayeredCharacterSetup.Configure(instance);
                var rig = layered.GetComponent<RigAuthoring>();
                rig.AnimationLibraries.AddRange(clipLibraries);
                ConfigureFootLock(layered);
                rig.InPlace = true;
                rig.Inertialize = true;
                var clips = AnimationDiscovery.Clips(rig).ToArray();
                rig.Autoplay = RequiredClip(clips, FirstDatabase[0].clipName);
                layered.MotionDatabase = LoadOrMakeDatabase(clips);
                layered.gameObject.AddComponent<StudioWalkProgramAuthoring>().Program = LoadOrMakeWalkProgram();
                var saved = PrefabUtility.SaveAsPrefabAsset(instance, CharacterPrefabPath);
                if (saved == null)
                    throw new InvalidOperationException("Could not save " + CharacterPrefabPath + ".");
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static MotionDatabaseAsset LoadOrMakeDatabase(AnimationClip[] clips)
        {
            var existing = AssetDatabase.LoadAssetAtPath<MotionDatabaseAsset>(DatabasePath);
            if (existing != null)
                return existing;
            var database = ScriptableObject.CreateInstance<MotionDatabaseAsset>();
            database.Weights = WalkProgramWeights;
            foreach (var (clipName, metresPerSecond) in FirstDatabase)
                database.Clips.Add(new MotionDatabaseAsset.ClipEntry
                {
                    Clip = RequiredClip(clips, clipName),
                    Looping = true,
                    UseFallbackVelocity = true,
                    FallbackPlanarVelocity = new Vector2(0f, metresPerSecond),
                });
            AssetDatabase.CreateAsset(database, DatabasePath);
            return database;
        }

        static StudioWalkProgram LoadOrMakeWalkProgram()
        {
            var existing = AssetDatabase.LoadAssetAtPath<StudioWalkProgram>(WalkProgramPath);
            if (existing != null)
                return existing;
            var program = ScriptableObject.CreateInstance<StudioWalkProgram>();
            foreach (var (metresPerSecond, seconds) in FirstWalkProgram)
                program.Steps.Add(new StudioWalkProgram.Step { Speed = metresPerSecond, Seconds = seconds });
            AssetDatabase.CreateAsset(program, WalkProgramPath);
            return program;
        }

        static AnimationClip RequiredClip(AnimationClip[] clips, string clipName) =>
            clips.FirstOrDefault(clip => clip.name == clipName)
            ?? throw new InvalidOperationException("The motion matching demo needs the clip '" + clipName + "' from com.humanoid.clips.");

        static SceneAsset LoadOrMakeCharacterScene(GameObject character)
        {
            var existing = AssetDatabase.LoadAssetAtPath<SceneAsset>(CharacterScenePath);
            if (existing != null)
                return existing;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(character, scene);
            if (!EditorSceneManager.SaveScene(scene, CharacterScenePath))
                throw new InvalidOperationException("Could not save " + CharacterScenePath + ".");
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(CharacterScenePath);
        }

        static void MakeDemoScene(SceneAsset characterScene)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var camera = Camera.main;
            camera.gameObject.AddComponent<StudioFootContacts>();
            camera.transform.position = new Vector3(2.4f, 1.5f, 3.2f);
            camera.transform.LookAt(new Vector3(0f, 0.9f, 0f));
            GameObject.CreatePrimitive(PrimitiveType.Plane).name = "Ground";
            var subScene = new GameObject("Motion Matching Character").AddComponent<SubScene>();
            subScene.SceneAsset = characterScene;
            subScene.AutoLoadScene = true;
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath + ".");
        }

        static void WriteReadmeIfMissing()
        {
            if (File.Exists(ReadmePath))
                return;
            File.WriteAllText(ReadmePath, string.Join("\n",
                "# Motion Matching Demo",
                "",
                "A mannequin whose clips are picked by motion matching (sa-motion's com.sa.unity.layers). A walk program asks it to stand, walk, jog and sprint in turn, and motion matching picks the clip from the Motion Database whose speed is closest, blending with inertialization.",
                "",
                "The two foot indicators read the live anchor weights. Foot locking needs CPU bones and both leg chains. The Reactions demo separately demonstrates ground raycasts.",
                "",
                "What to change:",
                "",
                "- `Walk Program.asset`: the speeds asked for, in metres per second, and how many seconds each lasts.",
                "- `Motion Database.asset`: the clips motion matching picks from. Each clip's Fallback Planar Velocity is its speed (y is forward, metres per second). Trajectory position starts at 3 and foot position and velocity at 0.5 so separate loops can switch gaits without matching the previous pose.",
                "- `Motion Matching Character.prefab`: Layered Character Authoring (query interval, foot lock, motion warp, timeline drivers) and Rig Authoring.",
                "",
                "The SA Timeline clips Motion Control, Event Marker and Motion Warp act on a character with Layered Character Authoring, like this one. Look At Weight needs IK Authoring with a head target, and Reaction Drive a Ragdoll Authoring.",
                "",
                "Studio > Build Motion Matching Demo makes this folder when it is missing. Delete the scene to rebuild it; the assets above are kept.",
                "Studio > Restore Motion Matching Demo Weights... applies the current demo weights to a previously built database.",
                ""));
            AssetDatabase.ImportAsset(ReadmePath);
        }
    }
}
