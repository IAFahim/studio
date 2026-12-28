using System;
using System.IO;
using System.Linq;
using Sv.Unity.Editor;
using Sv.Unity.Timelines;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Bond.Lego;
using Bond.Unity.SvLego;
using Gi.Entities.Authoring;
using Studio.Authoring;
using Studio.Showcase;
using TlUi;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    public static class StudioShowcaseBuilder
    {
        public const string Folder = "Assets/Showcase";
        public const string ScenePath = Folder + "/Studio Showcase.unity";
        public const string BuildMenu = "Studio/Build Showcase";
        internal const string InfluenceBuildMenu = "Bond/Build Influence Playground";
        internal const string SvBuildMenu = "Bond/Build Sv Lego Playground";
        internal const string InfluenceObjectsPath = "Assets/BondInfluencePlayground/Influence Playground Objects.unity";
        const string UndoName = "Build Studio Showcase";
        const string RebuildMenu = "Studio/Rebuild Showcase...";
        const string PanelSettingsPath = Folder + "/Studio Showcase Panel Settings.asset";
        const string ThemePath = Folder + "/Studio Showcase Theme.tss";
        const string ScreenPath = "Assets/Studio/Showcase/Studio Showcase.uxml";
        const string InfluenceProfilePath = "Assets/BondInfluencePlayground/World/Influence Profile.asset";
        const string GroundMaterialPath = "Assets/BondInfluencePlayground/World/Ground.mat";
        const string PullTimeline = Folder + "/Leader Pull.playable";
        const string PullScene = Folder + "/Leader and Crowd.unity";
        const string PullSources = Folder + "/Leader Health.asset";
        const string PullJson = Folder + "/leader-pull.json";
        const string PackFolder = Folder + "/Lego";
        const string SvWorldPath = "Assets/BondSvPlayground/Settings/BondSvLegoWorld.asset";

        public static bool IsBuilt => File.Exists(ScenePath);

        [MenuItem(BuildMenu, priority = 20)]
        public static void Build() => Open(false);

        [MenuItem(RebuildMenu, priority = 21)]
        internal static void Rebuild()
        {
            if (!CanRebuild()) return;
            RebuildDemo(ScenePath, () => EditorUtility.DisplayDialog("Rebuild Studio Showcase?",
                "This replaces the generated scene and its scene edits.\n\n" + ScenePath,
                "Rebuild", "Cancel"), BuildScene, BuildDependencies);
        }

        internal static void RebuildDemo(string path, Func<bool> confirm, Action<Scene> rebuild, Action buildDependencies = null)
        {
            if (!confirm()) return;
            DemoScenes.Open(path, () => rebuild(SceneManager.GetActiveScene()), buildDependencies);
        }

        [MenuItem(RebuildMenu, true)]
        static bool CanRebuild() => !EditorApplication.isPlayingOrWillChangePlaymode && IsBuilt;

        internal static void BuildMissing()
        {
            if (IsBuilt) return;
            BuildDependencies();
            BuildScene(default);
        }

        static void BuildDependencies()
        {
            if (!File.Exists(InfluenceObjectsPath)) BuildDependency(InfluenceBuildMenu);
            if (!File.Exists(SvWorldPath)) BuildDependency(SvBuildMenu);
        }

        static void BuildScene(Scene destination)
        {
            var profile = AssetDatabase.LoadAssetAtPath<GiProfile>(InfluenceProfilePath);
            var svWorld = AssetDatabase.LoadAssetAtPath<BondSvLegoWorldSettings>(SvWorldPath);
            var screen = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ScreenPath);
            if (profile == null || profile.Grids == null || profile.Grids.Count == 0) throw new InvalidOperationException("The Influence playground has no Gi profile with a grid at " + InfluenceProfilePath + ".");
            if (svWorld == null) throw new InvalidOperationException("The sv Lego world is missing at " + SvWorldPath + ".");
            if (screen == null) throw new InvalidOperationException("The showcase screen is missing at " + ScreenPath + ".");

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Showcase");
            LoadOrCreatePanelSettings();
            var grid = profile.Grids[0];

            var rebuilding = destination.IsValid();
            var mode = rebuilding ? NewSceneMode.Additive : NewSceneMode.Single;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, mode);
            SceneManager.SetActiveScene(scene);
            try
            {
                PopulateScene(scene, grid.Size, grid.Origin);
                if (rebuilding)
                    ReplaceSceneObjects(scene, destination);
                else
                {
                    RegisterNewSceneObjects(scene);
                    if (!EditorSceneManager.SaveScene(scene, ScenePath))
                        throw new InvalidOperationException("Could not save " + ScenePath + ".");
                }
            }
            finally
            {
                if (rebuilding)
                {
                    SceneManager.SetActiveScene(destination);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static void PopulateScene(Scene scene, float gridSize, Vector2 gridOrigin)
        {
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            var screen = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ScreenPath);
            var svWorld = AssetDatabase.LoadAssetAtPath<BondSvLegoWorldSettings>(SvWorldPath);
            var centre = gridOrigin + new Vector2(gridSize, gridSize) * 0.5f;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<Camera>(out var camera)) FrameCamera(camera, gridSize, centre);
            AddGround(gridSize, centre);

            var panelObject = new GameObject("Showcase Panel");
            var panelRenderer = panelObject.AddComponent<PanelRenderer>();
            panelRenderer.panelSettings = panelSettings;
            panelRenderer.visualTreeAsset = screen;
            var view = panelObject.AddComponent<StudioShowcaseView>();
            var panel = panelObject.AddComponent<TlUiPanel>();
            panel.Panel = panelRenderer;
            panel.DataSource = view;

            var showcase = new GameObject("Showcase").AddComponent<StudioShowcase>();
            showcase.SvWorld = svWorld;
            BuildPull(showcase);

            var subScene = new GameObject("Influence Playground Objects").AddComponent<SubScene>();
            subScene.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(PullScene);
            subScene.AutoLoadScene = true;
        }

        static void BuildPull(StudioShowcase showcase)
        {
            var binding = AssetDatabase.LoadAssetAtPath<SvWeave>(PullSources);
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(PullTimeline);
            if (binding == null && timeline == null && !File.Exists(PullScene))
            {
                const string leaderPath = "Assets/BondInfluencePlayground/Leader/Leader Timeline.playable";
                if (!AssetDatabase.IsValidFolder(PackFolder)) AssetDatabase.CreateFolder(Folder, "Lego");
                foreach (var file in SvPackAuthoring.FileNames)
                {
                    var path = PackFolder + "/" + file;
                    if (!File.Exists(path)) File.Copy("libs/sv/packs/lego/" + file, path);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                }

                if (!File.Exists(PullJson)) File.WriteAllText(PullJson, "{}");
                AssetDatabase.ImportAsset(PullJson, ImportAssetOptions.ForceSynchronousImport);
                binding = ScriptableObject.CreateInstance<SvWeave>();
                binding.Values = AssetDatabase.LoadAssetAtPath<TextAsset>(PackFolder + "/values.sv.json");
                binding.Timelines = AssetDatabase.LoadAssetAtPath<TextAsset>(PullJson);
                if (!AssetDatabase.CopyAsset(leaderPath, PullTimeline))
                    throw new IOException("Could not copy " + leaderPath);
                timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(PullTimeline);
                var pull = timeline.GetOutputTracks().SelectMany(track => track.GetClips())
                    .Select(clip => clip.asset).OfType<TlClip>().Single(clip => clip.Data.ClipType == typeof(global::Tl.Pack.Influence.AuraClip));
                AssetDatabase.CreateAsset(binding, PullSources);
                SvWeaveChain.Chain(new TlClipEditor.TlChainRequest
                {
                    Clip = pull, ParamPath = "Data.Gain_Param", Type = global::Tl.ParamType.Int
                }, binding, "showcase_pull", "*", @"{""terms"":[[""self.Health"",""0.16""]]}");
                AssetDatabase.SaveAssets();

                if (!AssetDatabase.CopyAsset(InfluenceObjectsPath, PullScene))
                    throw new IOException("Could not copy " + InfluenceObjectsPath);
                var objects = EditorSceneManager.OpenScene(PullScene, OpenSceneMode.Additive);
                try
                {
                    var leader = objects.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayableDirector>())
                        .Single(director => director.playableAsset == AssetDatabase.LoadAssetAtPath<TimelineAsset>(leaderPath));
                    leader.playableAsset = timeline;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(leader);
                    if (!EditorSceneManager.SaveScene(objects))
                        throw new IOException("Could not save " + PullScene);
                }
                finally
                {
                    EditorSceneManager.CloseScene(objects, true);
                }
            }
            if (binding == null || timeline == null || !File.Exists(PullScene))
                throw new InvalidOperationException("Restore Leader Health, Leader Pull and Leader and Crowd in Assets/Showcase before rebuilding.");
            showcase.LeaderPull = binding;
            AssignTimeline(showcase, timeline);
        }

        internal static void AssignTimeline(StudioShowcase showcase, TimelineAsset timeline)
        {
            showcase.LeaderTimeline = TlClipData.TimelineOf(timeline);
        }

        internal static TimelineAsset AssignedTimeline(StudioShowcase showcase)
        {
            if (!showcase.LeaderTimeline.IsValid) return null;
            string guid = global::Tl.TlAssetIds.ToHash128(showcase.LeaderTimeline.Asset).ToString();
            return AssetDatabase.LoadAssetAtPath<TimelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
        }

        static void RegisterNewSceneObjects(Scene scene)
        {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            foreach (var root in scene.GetRootGameObjects()) Undo.RegisterCreatedObjectUndo(root, UndoName);
            Undo.CollapseUndoOperations(group);
        }

        static void ReplaceSceneObjects(Scene source, Scene destination)
        {
            var oldRoots = destination.GetRootGameObjects();
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            try
            {
                foreach (var root in source.GetRootGameObjects())
                {
                    SceneManager.MoveGameObjectToScene(root, destination);
                    Undo.RegisterCreatedObjectUndo(root, UndoName);
                }
                foreach (var root in oldRoots) Undo.DestroyObjectImmediate(root);
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(destination);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        public static void OpenForPeople()
        {
            Open(false);
            StudioWindow.Open();
        }

        public static void Open(bool play)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (DemoScenes.HasDemo)
            {
                StudioWindow.OpenDemo(ScenePath, play, build: BuildMissing);
                return;
            }
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                BuildMissing();
                OpenExisting();
            }
            if (play) EditorApplication.EnterPlaymode();
        }

        static Scene OpenExisting()
        {
            var scene = SceneManager.GetActiveScene();
            return scene.path == ScenePath ? scene : EditorSceneManager.OpenScene(ScenePath);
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

        static void BuildDependency(string menu)
        {
            if (Array.Exists(StudioDemos.BuilderOutputs(menu), File.Exists))
                throw new InvalidOperationException("Some files for ‘" + menu + "’ are missing. Open that playground to check its saved assets.");
            if (!EditorApplication.ExecuteMenuItem(menu)) throw new InvalidOperationException("The menu item " + menu + " is missing. Is bond in libs/bond?");
        }
    }

    [CustomEditor(typeof(StudioShowcase)), CanEditMultipleObjects]
    sealed class StudioShowcaseInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, nameof(StudioShowcase.PackRuleName), nameof(StudioShowcase.StepsPerSecond));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(StudioShowcase.StepsPerSecond)),
                new GUIContent("Stat simulation steps per second", "Controls the health and power demo update rate."));
            DrawPackRule(serializedObject.FindProperty(nameof(StudioShowcase.PackRuleName)));
            serializedObject.ApplyModifiedProperties();
            if (serializedObject.isEditingMultipleObjects || !(target is StudioShowcase showcase)) return;
            var selected = StudioShowcaseBuilder.AssignedTimeline(showcase);
            var picked = (TimelineAsset)EditorGUILayout.ObjectField("Leader Timeline", selected, typeof(TimelineAsset), false);
            if (picked == selected) return;
            Undo.RecordObject(showcase, "Assign Leader Timeline");
            StudioShowcaseBuilder.AssignTimeline(showcase, picked);
            PrefabUtility.RecordPrefabInstancePropertyModifications(showcase);
        }

        static void DrawPackRule(SerializedProperty ruleName)
        {
            var rules = BondGeneratedRules.Names;
            var picked = Array.IndexOf(rules, ruleName.stringValue);
            using (new EditorGUI.MixedValueScope(ruleName.hasMultipleDifferentValues))
            {
                var choice = EditorGUILayout.Popup(new GUIContent("Pack Rule", "The Lego pack rule the showcase arms at Start."), picked, Array.ConvertAll(rules, rule => new GUIContent(rule)));
                if (choice != picked && choice >= 0)
                    ruleName.stringValue = rules[choice];
            }
            if (ruleName.hasMultipleDifferentValues)
                return;
            if (picked < 0)
                EditorGUILayout.HelpBox("‘" + ruleName.stringValue + "’ is not a rule of the Lego pack, so the showcase arms no rule. Pick one above.", MessageType.Warning);
            else
                EditorGUILayout.LabelField(BondGeneratedRules.Words[picked], EditorStyles.wordWrappedLabel);
        }
    }
}
