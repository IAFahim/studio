using System;
using System.IO;
using Bond.Unity.SvLego;
using Gi.Entities.Authoring;
using Studio.Showcase;
using TlUi;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    public static class StudioShowcaseBuilder
    {
        public const string Folder = "Assets/Showcase";
        public const string ScenePath = Folder + "/Studio Showcase.unity";
        public const string BuildMenu = "Studio/Build Showcase";
        const string PanelSettingsPath = Folder + "/Studio Showcase Panel Settings.asset";
        const string ThemePath = Folder + "/Studio Showcase Theme.tss";
        const string ScreenPath = "Assets/Studio/Showcase/Studio Showcase.uxml";
        const string InfluenceObjectsPath = "Assets/BondInfluencePlayground/Influence Playground Objects.unity";
        const string InfluenceProfilePath = "Assets/BondInfluencePlayground/World/Influence Profile.asset";
        const string GroundMaterialPath = "Assets/BondInfluencePlayground/World/Ground.mat";
        const string SvWorldPath = "Assets/BondSvPlayground/Settings/BondSvLegoWorld.asset";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 20)]
        public static void Build()
        {
            if (!File.Exists(InfluenceObjectsPath)) RunMenu("Bond/Build Influence Playground");
            if (!File.Exists(SvWorldPath)) RunMenu("Bond/Build Sv Lego Playground");

            var profile = AssetDatabase.LoadAssetAtPath<GiProfile>(InfluenceProfilePath);
            var svWorld = AssetDatabase.LoadAssetAtPath<BondSvLegoWorldSettings>(SvWorldPath);
            var screen = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ScreenPath);
            if (profile == null || profile.Grids == null || profile.Grids.Count == 0) throw new InvalidOperationException("The Influence playground has no Gi profile with a grid at " + InfluenceProfilePath + ".");
            if (svWorld == null) throw new InvalidOperationException("The sv Lego world is missing at " + SvWorldPath + ".");
            if (screen == null) throw new InvalidOperationException("The showcase screen is missing at " + ScreenPath + ".");

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Showcase");
            LoadOrCreatePanelSettings();
            var grid = profile.Grids[0];

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            screen = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ScreenPath);
            svWorld = AssetDatabase.LoadAssetAtPath<BondSvLegoWorldSettings>(SvWorldPath);
            var centre = grid.Origin + new Vector2(grid.Size, grid.Size) * 0.5f;
            FrameCamera(Camera.main, grid.Size, centre);
            AddGround(grid.Size, centre);

            var panelObject = new GameObject("Showcase Panel");
            var panelRenderer = panelObject.AddComponent<PanelRenderer>();
            panelRenderer.panelSettings = panelSettings;
            panelRenderer.visualTreeAsset = screen;
            var view = panelObject.AddComponent<StudioShowcaseView>();
            var panel = panelObject.AddComponent<TlUiPanel>();
            panel.Panel = panelRenderer;
            panel.DataSource = view;

            new GameObject("Showcase").AddComponent<StudioShowcase>().SvWorld = svWorld;

            var subScene = new GameObject("Influence Playground Objects").AddComponent<SubScene>();
            subScene.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(InfluenceObjectsPath);
            subScene.AutoLoadScene = true;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        public static void OpenForPeople()
        {
            if (!IsBuilt) Build();
            EditorSceneManager.OpenScene(ScenePath);
            StudioWindow.Open();
        }

        public static void Open(bool play)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!IsBuilt) Build();
            EditorSceneManager.OpenScene(ScenePath);
            if (play) EditorApplication.EnterPlaymode();
        }

        static void FrameCamera(Camera camera, float size, Vector2 centre)
        {
            camera.orthographic = true;
            camera.orthographicSize = size * 0.54f;
            camera.transform.position = new Vector3(centre.x - size * 0.34f, size, centre.y);
            camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            camera.farClipPlane = size * 2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.075f, 0.082f, 0.098f);
        }

        static void AddGround(float size, Vector2 centre)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.position = new Vector3(centre.x, 0f, centre.y);
            ground.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
            var material = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
            if (material != null) ground.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static PanelSettings LoadOrCreatePanelSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (existing != null) return existing;
            if (!File.Exists(ThemePath))
            {
                File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ThemePath, ImportAssetOptions.ForceSynchronousImport);
            }

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1f;
            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        static void RunMenu(string menu)
        {
            if (!EditorApplication.ExecuteMenuItem(menu)) throw new InvalidOperationException("The menu item " + menu + " is missing. Is bond in libs/bond?");
        }
    }
}
