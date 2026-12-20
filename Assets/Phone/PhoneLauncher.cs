using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Phone
{
    public sealed class PhoneLauncher : MonoBehaviour
    {
        [HideInInspector] public int Showcase;
        [HideInInspector] public int[] SquareFields;
        [HideInInspector] public int[] FullHeight;
        Camera view;
        Vector3 originalPosition;
        float originalSize;
        float originalFov;
        Vector2Int resolution;
        PanelSettings showcasePanel;
        int scene;
        float windowStart;
        int frames;
        float worst;

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            bool capture = false;
            scene = Showcase;
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
            {
                scene = intent.Call<int>("getIntExtra", "scene", Showcase);
                capture = intent.Call<bool>("getBooleanExtra", "capture", false);
            }
#endif
            if (scene < 1 || scene >= SceneManager.sceneCountInBuildSettings) scene = Showcase;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
                pipeline.renderScale = 1f;
            Debug.Log($"PHONE scenes {SceneManager.sceneCountInBuildSettings} opening {scene} {SceneUtility.GetScenePathByBuildIndex(scene)}");
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            view = Camera.main;
            if (view != null)
            {
                originalPosition = view.transform.position;
                originalSize = view.orthographicSize;
                originalFov = view.fieldOfView;
            }

            foreach (var panel in Resources.FindObjectsOfTypeAll<PanelSettings>())
            {
                if (panel.targetTexture != null || panel.scaleMode != PanelScaleMode.ScaleWithScreenSize) continue;
                panel.screenMatchMode = PanelScreenMatchMode.Expand;
                if (scene == Showcase) showcasePanel = panel;
            }

            windowStart = Time.realtimeSinceStartup;
            if (!capture) yield break;
            yield return Capture(ScreenOrientation.Portrait);
            yield return Capture(ScreenOrientation.LandscapeLeft);
            Screen.orientation = ScreenOrientation.AutoRotation;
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
            if (view == null) return;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size != resolution && size.x > 0 && size.y > 0)
            {
                resolution = size;
                Frame((float)size.x / size.y);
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
            float width = System.Array.IndexOf(SquareFields, scene) >= 0 ? 1f : 16f / 9f;
            float fit = Mathf.Max(1f, width / aspect);
            if (view.orthographic) view.orthographicSize = originalSize * fit;
            else view.fieldOfView = Camera.HorizontalToVerticalFieldOfView(originalFov, 1f / fit);
        }
    }
}
