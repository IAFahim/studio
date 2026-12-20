using System;
using System.IO;
using System.Linq;
using SA;
using SA.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Studio.AnimationLab.Editor
{
    public static partial class AnimationStageBuilder
    {
        public const string Folder = "Assets/Samples/Studio Animation";
        public const string Scene = Folder + "/Showcase.unity";
        const string Actors = Folder + "/Cast.unity";
        const string Settings = Folder + "/Stage.asset";
        const string Source = "Assets/Studio/AnimationLab/";
        const string Models = "Packages/com.humanoid.clips/Models/";

        public static void BuildActors()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Samples"))
                AssetDatabase.CreateFolder("Assets", "Samples");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Samples", "Studio Animation");
            if (File.Exists(Actors)) return;
            var previous = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(previous.path) && previous.isDirty)
                throw new InvalidOperationException("Save the current scene before building the animation stage.");
            var mode = string.IsNullOrEmpty(previous.path) ? NewSceneMode.Single : NewSceneMode.Additive;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            EditorSceneManager.SetActiveScene(scene);
            try
            {
                var hero = Character("Stage hero");
                var settings = LoadSettings(hero);
                LimitClips(hero, settings.Idle, settings.Walk, settings.Run, settings.Sprint, settings.Gesture,
                    settings.Dance, settings.Punch, settings.Spell, settings.Flinch);
                hero.Autoplay = settings.Idle;
                hero.Inertialize = true;
                hero.gameObject.AddComponent<StageActorAuthoring>().Settings = settings;
                StudioTargetBuilder.Configure(hero);
                ColorRig(hero, settings);

                var model = Character("Shape model");
                LimitClips(model, settings.Idle, settings.Walk, settings.Run);
                var stage = model.gameObject.AddComponent<StageActorAuthoring>();
                stage.Settings = settings;
                stage.Proportions = true;
                StudioShapeBuilder.Configure(model, Folder, settings.Idle, settings.Walk, settings.Run);
                ColorRig(model, settings);
                if (!EditorSceneManager.SaveScene(scene, Actors)) throw new IOException($"Could not save {Actors}.");
                AssetDatabase.SaveAssets();
                Debug.Log($"SA stage created {Actors} with a CPU hero and a shared-family Shape rig.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) EditorSceneManager.SetActiveScene(previous);
                if (mode == NewSceneMode.Additive) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static RigAuthoring Character(string name)
        {
            var model = Require<GameObject>(Models + "Mannequin_F.fbx");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = name;
            var rig = CharacterSetup.Configure(instance);
            rig.AnimationLibraries.Add(Require<GameObject>(Models + "UAL1_Standard.fbx"));
            rig.AnimationLibraries.Add(Require<GameObject>(Models + "UAL2_Standard.fbx"));
            rig.InPlace = true;
            rig.Engine = Engine.Cpu;
            return rig;
        }

        static void LimitClips(RigAuthoring rig, params AnimationClip[] clips)
        {
            rig.DiscoverClips = false;
            rig.AnimationLibraries.Clear();
            rig.Clips.Clear();
            rig.Clips.AddRange(clips);
        }

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException($"The animation stage needs {path}.");

        static AnimationStageSettings LoadSettings(RigAuthoring hero)
        {
            if (File.Exists(Settings)) return Require<AnimationStageSettings>(Settings);
            var settings = ScriptableObject.CreateInstance<AnimationStageSettings>();
            var clips = AnimationDiscovery.Clips(hero);
            AnimationClip Motion(string name) => clips.FirstOrDefault(clip => clip.name == name)
                ?? throw new InvalidOperationException($"The Humanoid Clips packs need {name}.");
            settings.Idle = Motion("Idle_Loop");
            settings.Walk = Motion("Walk_Loop");
            settings.Run = Motion("Jog_Fwd_Loop");
            settings.Sprint = Motion("Sprint_Loop");
            settings.Gesture = Motion("Idle_Talking_Loop");
            settings.Punch = Motion("Punch_Cross");
            settings.Dance = Motion("Dance_Loop");
            settings.Flinch = Motion("Hit_Head");
            settings.Spell = Motion("Spell_Simple_Shoot");
            settings.Deform = Require<ComputeShader>(Source + "PoseCache.compute");
            settings.Crowd = MaterialFor("Ensemble", Require<Shader>(Source + "StageCrowd.shader"));
            settings.Impostors = MaterialFor("Distance", Require<Shader>(Source + "StageImpostors.shader"));
            settings.Quad = MakeQuad();
            var source = hero.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            settings.Geometry = MakeLevels(source);
            settings.FullGeometry = Level(source, 0);
            AssetDatabase.CreateAsset(settings, Settings);
            return settings;
        }

        static void ColorRig(RigAuthoring rig, AnimationStageSettings settings)
        {
            var renderer = rig.GetComponentInChildren<MeshRenderer>(true);
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var path = Folder + $"/Mannequin {i}.mat";
                if (File.Exists(path)) materials[i] = Require<Material>(path);
                else
                {
                    var material = new Material(materials[i]);
                    material.SetColor("_BaseColor", i == 0 ? settings.Hero : settings.Accent);
                    material.SetFloat("_Smoothness", 0.44f);
                    material.SetFloat("_Metallic", 0.24f);
                    AssetDatabase.CreateAsset(material, path);
                    materials[i] = material;
                }
            }
            renderer.sharedMaterials = materials;
        }

        static Material MaterialFor(string name, Shader shader)
        {
            string path = Folder + "/" + name + ".mat";
            if (File.Exists(path)) return Require<Material>(path);
            var material = new Material(shader) { enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Mesh MakeQuad()
        {
            var path = Folder + "/Distant quad.asset";
            if (File.Exists(path)) return Require<Mesh>(path);
            var mesh = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.up, Vector3.right, Vector3.up + Vector3.right },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Mesh[] MakeLevels(Mesh original)
        {
            var levels = Object.Instantiate(original);
            try
            {
                MeshLodUtility.GenerateMeshLods(levels, 7);
                if (levels.lodCount < 2 || levels.vertexCount != original.vertexCount || original.bindposes.Length > 256)
                    throw new InvalidOperationException("The stage needs a skinned mannequin with up to 256 bones and generated detail levels.");
                return new[] { 3, 4, 5, 6, 7 }.Select(level => Level(levels, level)).ToArray();
            }
            finally
            {
                Object.DestroyImmediate(levels);
            }
        }

        static Mesh Level(Mesh levels, int number)
        {
            var path = Folder + $"/Detail {number}.asset";
            if (File.Exists(path)) return Require<Mesh>(path);
            var level = Math.Min(number, levels.lodCount - 1);
            var parts = Enumerable.Range(0, levels.subMeshCount).Select(part => levels.GetIndices(part, level, true)).ToArray();
            var used = parts.SelectMany(part => part).Distinct().ToArray();
            var remap = new int[levels.vertexCount];
            var trim = new Color32[used.Length];
            for (int i = 0; i < used.Length; i++) remap[used[i]] = i;
            foreach (int index in parts.Skip(1).SelectMany(part => part))
                trim[remap[index]] = new Color32(255, 0, 0, 255);
            T[] Copy<T>(T[] values) => used.Select(index => values[index]).ToArray();
            var mesh = new Mesh
            {
                vertices = Copy(levels.vertices), normals = Copy(levels.normals), colors32 = trim,
                bindposes = levels.bindposes, boneWeights = Copy(levels.boneWeights),
                triangles = parts.SelectMany(part => part).Select(index => remap[index]).ToArray(),
                bounds = levels.bounds
            };
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
