using System;
using System.IO;
using System.Linq;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Studio.AnimationLab.Editor
{
    public static partial class AnimationStageBuilder
    {
        public static void PlayPreview(float seconds)
        {
            var stage = UnityEngine.Object.FindAnyObjectByType<AnimationStage>();
            if (stage) stage.PlayGuide(seconds);
        }

        [MenuItem("Studio/Build Animation Studio")]
        public static void Build()
        {
            BuildActors();
            if (File.Exists(Scene))
            {
                var existing = Require<AnimationStageSettings>(Settings);
                if (!existing.FullGeometry && existing.Geometry.Length > 0)
                {
                    var original = Require<GameObject>(Models + "Mannequin_F.fbx").GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (original && original.sharedMesh.bindposes.Length == existing.Geometry[0].bindposes.Length)
                    {
                        existing.FullGeometry = Level(original.sharedMesh, 0);
                        EditorUtility.SetDirty(existing);
                        AssetDatabase.SaveAssetIfDirty(existing);
                    }
                }
                return;
            }
            var previous = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(previous.path) && previous.isDirty)
                throw new InvalidOperationException("Save the active scene before building Animation Studio.");
            bool additive = !string.IsNullOrEmpty(previous.path) && previous.path != Actors;
            if (!additive && previous.isDirty)
                throw new InvalidOperationException("Save Cast before building Animation Studio.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            try
            {
                var roots = scene.GetRootGameObjects();
                var camera = roots.Select(root => root.GetComponent<Camera>()).First(item => item != null);
                var light = roots.Select(root => root.GetComponent<Light>()).First(item => item != null);
                var settings = Require<AnimationStageSettings>(Settings);
                var stage = new GameObject("Animation Studio").AddComponent<AnimationStage>();
                stage.Settings = settings;
                stage.Targets = StudioTargetBuilder.LoadOrCreateSettings();
                stage.Camera = camera;
                stage.Sun = light;
                light.transform.rotation = Quaternion.LookRotation(-settings.KeyLight.normalized);
                light.color = new Color(1, .95f, .89f);
                light.intensity = 1.45f;
                light.shadows = LightShadows.Hard;
                light.shadowBias = .15f;
                light.shadowNormalBias = .19f;
                RenderSettings.sun = light;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.65f, .76f, .88f);
                RenderSettings.ambientEquatorColor = new Color(.37f, .46f, .55f);
                RenderSettings.ambientGroundColor = new Color(.15f, .22f, .31f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.085f, .12f, .17f);
                camera.allowHDR = false;
                StageCamera.Frame(camera, settings, new Rect(0, 0, 1, 1), StagePage.Crowd, StageView.FrontRow, settings.StartingCount, false, false);

                var floor = MaterialFor("Stage floor", Require<Shader>(Source + "StageFloor.shader"));
                Prop(PrimitiveType.Plane, "Floor", floor, Vector3.zero, new Vector3(300, 1, 300)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                stage.Marker = Prop(PrimitiveType.Sphere, "Drag target", Lit("Reach", settings.Accent), stage.Targets.TargetPosition, Vector3.one * .105f);
                stage.Step = Prop(PrimitiveType.Cube, "Right foot support", Lit("Step", settings.Near), stage.Targets.StepCenter, stage.Targets.StepSize);
                stage.Marker.gameObject.SetActive(false);
                stage.Step.gameObject.SetActive(false);

                var panel = new GameObject("Animation Controls").AddComponent<UIDocument>();
                panel.panelSettings = LoadPanel();
                panel.visualTreeAsset = Require<VisualTreeAsset>(Source + "Stage.uxml");
                stage.Controls = panel;

                var actors = new GameObject("Cast").AddComponent<SubScene>();
                actors.SceneAsset = Require<SceneAsset>(Actors);
                actors.AutoLoadScene = true;
                if (!EditorSceneManager.SaveScene(scene, Scene)) throw new IOException($"Could not save {Scene}.");
                AssetDatabase.SaveAssets();
                Debug.Log($"SA stage built {Scene} with {string.Join(", ", settings.Geometry.Select(mesh => mesh.vertexCount))} vertices per detail level.");
            }
            finally
            {
                if (additive)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static Transform Prop(PrimitiveType type, string name, Material material, Vector3 position, Vector3 size)
        {
            var item = GameObject.CreatePrimitive(type);
            item.name = name;
            UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
            item.GetComponent<MeshRenderer>().sharedMaterial = material;
            item.transform.position = position;
            item.transform.localScale = size;
            return item.transform;
        }

        static Material Lit(string name, Color color)
        {
            var path = Folder + "/" + name + ".mat";
            if (File.Exists(path)) return Require<Material>(path);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .42f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static PanelSettings LoadPanel()
        {
            const string path = Folder + "/Stage panel.asset";
            if (File.Exists(path)) return Require<PanelSettings>(path);
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Require<ThemeStyleSheet>(Source + "Stage.tss");
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            AssetDatabase.CreateAsset(panel, path);
            return panel;
        }
    }
}
