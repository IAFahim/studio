using System.Collections;
using System.IO;
using Bond.Unity.SvLego;
using Studio.AnimationLab;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Phone
{
    public struct PhoneCrowdLimits : IComponentData
    {
        public int Dancers;
    }

    public sealed class PhoneLauncher : MonoBehaviour
    {
        [HideInInspector] public int Showcase;
        [HideInInspector] public int Animation;
        [HideInInspector] public int Clips;
        [HideInInspector] public int Matching;
        [HideInInspector] public int Reactions;
        [HideInInspector] public UIDocument Menu;
        [HideInInspector] public Light Fill;
        PhoneAnimationMenu navigation;
        bool loading;
        object tourOwner;
        AnimationStage tourGuide;
        ulong tourGuideRun;
        [HideInInspector] public int[] SquareFields;
        [HideInInspector] public int[] FullHeight;
        Camera view;
        Vector3 originalPosition;
        float originalSize;
        float originalFov;
        Vector2Int resolution;
        PanelSettings showcasePanel;
        PanelRenderer timelinePanel;
        string demo;
        VisualElement bondRoot;
        PanelSettings bondPanel;
        int scene;
        float windowStart;
        int frames;
        float worst;

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            bool capture = false;
            bool reverse = false;
            bool tour = false;
            var limits = new PhoneCrowdLimits { Dancers = 1000 };
            var launch = new StageLaunch { View = StageView.CloseUp };
            scene = Showcase;
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
            {
                scene = intent.Call<int>("getIntExtra", "scene", Showcase);
                capture = intent.Call<bool>("getBooleanExtra", "capture", false);
                reverse = intent.Call<bool>("getBooleanExtra", "reverse", false);
                tour = intent.Call<bool>("getBooleanExtra", "tour", false);
                launch.Count = intent.Call<int>("getIntExtra", "actors", 0);
                launch.Page = (StagePage)Mathf.Clamp(intent.Call<int>("getIntExtra", "page", 0), 0, 3);
                launch.View = (StageView)Mathf.Clamp(intent.Call<int>("getIntExtra", "view", launch.Count > 0 ? 0 : 2), 0, 2);
                launch.Individual = intent.Call<bool>("getBooleanExtra", "individual", false);
                launch.Burst = intent.Call<bool>("getBooleanExtra", "burst", false);
                launch.Compare = intent.Call<bool>("getBooleanExtra", "compare", false);
                launch.MoveStep = intent.Call<bool>("getBooleanExtra", "movestep", false);
                launch.Cached = intent.Call<bool>("getBooleanExtra", "cached", false);
                launch.Geometry = intent.Call<bool>("getBooleanExtra", "geometry", false);
                launch.HighDetail = intent.Call<bool>("getBooleanExtra", "detail", false);
                launch.NoShadows = intent.Call<bool>("getBooleanExtra", "noshadows", false);
                launch.Dance = intent.Call<bool>("getBooleanExtra", "dance", false);
                launch.InspectStep = intent.Call<bool>("getBooleanExtra", "feet", false);
                launch.Posed = intent.Call<bool>("getBooleanExtra", "posed", false);
                limits.Dancers = Mathf.Clamp(intent.Call<int>("getIntExtra", "dancers", limits.Dancers), 1, 100000);
            }
#endif
            if (scene < 1 || scene >= SceneManager.sceneCountInBuildSettings) scene = Showcase;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
                pipeline.renderScale = 1f;
            Debug.Log($"PHONE graphics {SystemInfo.graphicsDeviceType} compute {SystemInfo.supportsComputeShaders} shader level {SystemInfo.graphicsShaderLevel}");
            var world = World.DefaultGameObjectInjectionWorld;
            if (world != null && world.IsCreated)
            {
                var entities = world.EntityManager;
                var config = entities.CreateEntity(typeof(PhoneCrowdLimits));
                entities.SetComponentData(config, limits);
                if (scene == Animation) entities.CreateSingleton(launch);
            }
            if (Menu != null)
                navigation = new PhoneAnimationMenu(this, Navigate, PlayTour);
            if (tour && navigation != null)
                yield return Tour(capture);
            else
                yield return Open(scene, capture, reverse);
        }

        void Navigate(int next)
        {
            if (loading) return;
            CancelTour();
            if (next != scene) StartCoroutine(Open(next, false, false));
        }

        void PlayTour()
        {
            if (!loading && tourOwner == null) StartCoroutine(Tour(false));
        }

        void CancelTour()
        {
            tourOwner = null;
            if (tourGuide != null && tourGuide.GuideRun == tourGuideRun) tourGuide.StopGuide();
            tourGuide = null;
        }

        IEnumerator Tour(bool capture)
        {
            var owner = new object();
            tourOwner = owner;
            bool guided = false;
            foreach (var next in new[] { Animation, Clips, Matching, Reactions, Animation, Showcase })
            {
                if (next <= 0) continue;
                yield return Open(next, capture, false);
                if (tourOwner != owner) yield break;
                if (!capture && !guided && scene == Animation && FindAnyObjectByType<AnimationStage>() is { } stage)
                {
                    guided = true;
                    stage.PlayGuide();
                    var guideRun = stage.GuideRun;
                    tourGuide = stage;
                    tourGuideRun = guideRun;
                    while (tourOwner == owner && stage && stage.GuideRun == guideRun && stage.Guiding) yield return null;
                    if (tourOwner != owner) yield break;
                    tourGuide = null;
                    if (!stage || stage.GuideRun != guideRun || !stage.GuideCompleted)
                    {
                        tourOwner = null;
                        yield break;
                    }
                }
                else if (!capture)
                {
                    var until = Time.realtimeSinceStartup + 7f;
                    while (tourOwner == owner && Time.realtimeSinceStartup < until) yield return null;
                }
                if (tourOwner != owner) yield break;
            }
            tourOwner = null;
            Debug.Log("PHONE completed animation tour");
        }

        IEnumerator Open(int next, bool capture, bool reverse)
        {
            loading = true;
            scene = next;
            navigation?.Show(0);
            ReleaseTimelinePanel();
            if (Fill != null) Fill.enabled = scene == Matching || scene == Clips || scene == Reactions;
            view = null;
            bondPanel = null;
            bondRoot = null;
            showcasePanel = null;
            resolution = default;
            frames = 0;
            worst = 0;
            Debug.Log($"PHONE scenes {SceneManager.sceneCountInBuildSettings} opening {scene} {SceneUtility.GetScenePathByBuildIndex(scene)}");
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            demo = SceneManager.GetActiveScene().name;
            if (Fill != null && Fill.enabled) RenderSettings.sun = Fill;
            var playground = FindAnyObjectByType<BondSvLegoPlayground>();
            if (playground != null)
            {
                while (playground.isActiveAndEnabled && playground.IsWaitingForTheScene) yield return null;
                ShareUnitMaterial(playground);
            }
            if (demo is "Basics" or "Hud") BindTimelinePanel();
            foreach (var document in FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude))
            {
                var root = document.rootVisualElement?.Q(className: "bond-root");
                if (root == null) continue;
                bondPanel = document.panelSettings;
                bondRoot = root;
                break;
            }
            view = Camera.main;
            if (view != null)
            {
                if (demo is "Hello" or "Control Demo" or "Force Demo" or "Events Demo" or "Crowd Demo"
                    or "Motion Demo" or "Stats Demo" or "Inventory Demo" or "Basics" or "Hud" or "Inventory" or "Menu")
                {
                    view.clearFlags = CameraClearFlags.SolidColor;
                    view.backgroundColor = new Color(0.06f, 0.085f, 0.13f);
                }
                originalPosition = view.transform.position;
                originalSize = view.orthographicSize;
                originalFov = view.fieldOfView;
            }

            foreach (var panel in Resources.FindObjectsOfTypeAll<PanelSettings>())
            {
                if (panel.targetTexture != null || panel.scaleMode != PanelScaleMode.ScaleWithScreenSize) continue;
                panel.screenMatchMode = PanelScreenMatchMode.Expand;
                panel.referenceResolution = demo switch
                {
                    "Basics" => new Vector2Int(520, 580),
                    "Hud" => new Vector2Int(604, 680),
                    "Menu" => new Vector2Int(640, 680),
                    "Cards" => new Vector2Int(1120, 800),
                    "Inventory" => new Vector2Int(1320, 820),
                    _ => panel.referenceResolution
                };
                if (scene == Showcase) showcasePanel = panel;
            }

            windowStart = Time.realtimeSinceStartup;
            navigation?.Show(scene);
            loading = capture;
            if (!capture) yield break;
            yield return Capture(ScreenOrientation.Portrait);
            yield return Capture(ScreenOrientation.LandscapeLeft);
            if (reverse)
            {
                yield return Capture(ScreenOrientation.Portrait);
                yield return Capture(ScreenOrientation.LandscapeRight);
            }
            Screen.orientation = ScreenOrientation.AutoRotation;
            loading = false;
        }

        void ReleaseTimelinePanel()
        {
            if (timelinePanel != null)
                timelinePanel.UnregisterUIReloadCallback(CenterTimelinePanel);
            timelinePanel = null;
        }

        void OnDisable() => ReleaseTimelinePanel();

        void BindTimelinePanel()
        {
            foreach (var panel in FindObjectsByType<PanelRenderer>(FindObjectsInactive.Exclude))
            {
                if (panel.gameObject.scene != SceneManager.GetActiveScene()) continue;
                timelinePanel = panel;
                panel.RegisterUIReloadCallback(CenterTimelinePanel);
                return;
            }
        }

        void CenterTimelinePanel(PanelRenderer panel, VisualElement root, int version)
        {
            var content = root?.Q(demo == "Basics" ? "screen" : "hud");
            if (content?.parent == null) return;
            content.style.alignSelf = Align.Center;
            content.style.flexGrow = 0;
            content.parent.style.justifyContent = Justify.Center;
            content.parent.style.flexGrow = 1;
        }

        static void ShareUnitMaterial(BondSvLegoPlayground playground)
        {
            if (playground.UnitsRoot == null || playground.Floor == null) return;
            var material = playground.Floor.sharedMaterial;
            if (material == null) return;
            foreach (var renderer in playground.UnitsRoot.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterial = material;
        }

        void FrameBond(bool portrait)
        {
            bondPanel.referenceResolution = portrait ? new Vector2Int(944, 1640) : new Vector2Int(1920, 1080);
            bondRoot.style.height = portrait ? Length.Percent(48f) : Length.Percent(100f);
            bondRoot.style.flexGrow = portrait ? 0f : 1f;
            bondRoot.Query(className: "bond-bar").ForEach(bar => bar.style.flexWrap = portrait ? Wrap.Wrap : Wrap.NoWrap);
            view.ResetProjectionMatrix();
            if (!portrait) return;
            var projection = view.projectionMatrix;
            projection.m12 += 0.44f;
            view.projectionMatrix = projection;
        }

        IEnumerator Capture(ScreenOrientation orientation)
        {
            Screen.orientation = orientation;
            float deadline = Time.realtimeSinceStartup + 12f;
            bool portrait = orientation == ScreenOrientation.Portrait;
            while ((Screen.width < Screen.height) != portrait)
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Debug.LogError($"PHONE rotation timed out {scene} {orientation}");
                    yield break;
                }
                yield return null;
            }

            yield return new WaitForSecondsRealtime(3f);
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            string name = $"demo-{scene}-{orientation}.png";
            File.WriteAllBytes(Path.Combine(Application.persistentDataPath, name), texture.EncodeToPNG());
            Destroy(texture);
            Debug.Log($"PHONE saved {name} {Screen.width}x{Screen.height}");
        }

        void LateUpdate()
        {
            navigation?.Resize();
            if (view == null) return;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size != resolution && size.x > 0 && size.y > 0)
            {
                resolution = size;
                view.ResetAspect();
                view.rect = new Rect(0f, 0f, 1f, 1f);
                Frame((float)size.x / size.y);
                Debug.Log($"PHONE viewport {view.pixelWidth}x{view.pixelHeight} display {size.x}x{size.y}");
            }

            frames++;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            float elapsed = Time.realtimeSinceStartup - windowStart;
            if (elapsed < 3f) return;
            Debug.Log($"PHONE {SceneManager.GetActiveScene().name} fps {frames / elapsed:0.0} worst {worst * 1000f:0} ms");
            windowStart = Time.realtimeSinceStartup;
            frames = 0;
            worst = 0f;
        }

        void Frame(float aspect)
        {
            if (scene == Animation || scene == Clips) return;
            if (scene == Matching)
            {
                view.ResetProjectionMatrix();
                var projection = view.projectionMatrix;
                projection.m12 = aspect > 1 ? -.15f : -.055f;
                view.projectionMatrix = projection;
                return;
            }
            if (scene == Showcase)
            {
                bool stacked = aspect < 1f;
                if (showcasePanel != null)
                {
                    showcasePanel.referenceResolution = stacked ? new Vector2Int(760, 1560) : new Vector2Int(1920, 1080);
                    showcasePanel.screenMatchMode = PanelScreenMatchMode.Expand;
                }

                view.orthographicSize = stacked ? originalSize * Mathf.Max(2f, 1f / aspect) : originalSize;
                view.transform.position = stacked
                    ? originalPosition + view.transform.right * (originalSize * 0.34f / 0.54f) + view.transform.up * (view.orthographicSize - originalSize)
                    : originalPosition;
                return;
            }

            if (System.Array.IndexOf(FullHeight, scene) >= 0) return;
            float width = System.Array.IndexOf(SquareFields, scene) >= 0 ? 1f : demo switch
            {
                "Hello" => 1.24f,
                "Many At Once" => 0.94f,
                "Force Demo" or "Control Demo" or "Stats Demo" or "Inventory Demo" => 0.92f,
                "Motion Demo" or "Events Demo" => 1.12f,
                "Crowd Demo" => 1.08f,
                "Showcase" => 1.63f,
                "ReactionsDemoUAL" => 1.1f,
                "Py Demo" => 1.16f,
                "Influence Playground" => 1.1f,
                "Clip Switcher" => 1.35f,
                "Playground" => 0.82f,
                "BondPlayground" or "BondSvPlayground" or "Bond Timeline Unit" => 1.06f,
                _ => 16f / 9f
            };
            float fit = Mathf.Max(1f, width / aspect);
            if (view.orthographic)
            {
                float size = demo is "Crowd" or "Influence Playground" ? Mathf.Max(originalSize, 69f) : originalSize;
                view.orthographicSize = size * fit;
            }
            else
            {
                float fov = originalFov * (demo switch
                {
                    "Playground" => 0.70f,
                    "Many At Once" => 0.76f,
                    _ => 1f
                });
                view.fieldOfView = Camera.HorizontalToVerticalFieldOfView(fov, 1f / fit);
            }
            if (bondPanel != null) FrameBond(aspect < 1f);
        }
    }
}
