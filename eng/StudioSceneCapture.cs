using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Entities;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

public sealed class StudioSceneCapture
{
    const int Width = 1920;
    const int Height = 1080;
    const double SceneTimeout = 45;
    const double ExitTimeout = 20;

    [Serializable]
    sealed class Shot
    {
        public string name;
        public string scene;
        public string status = "pending";
        public string camera = "";
        public string ui = "camera-only";
        public string detail = "";
        public float gameSeconds;

        public Shot(string name, string scene)
        {
            this.name = name;
            this.scene = scene;
        }
    }

    [Serializable]
    sealed class Manifest
    {
        public string status = "running";
        public string target = "scenes";
        public string method = "game-camera-render";
        public string editorVersion = Application.unityVersion;
        public string graphicsDevice = SystemInfo.graphicsDeviceType.ToString();
        public string renderer = SystemInfo.graphicsDeviceName;
        public int width = Width;
        public int height = Height;
        public Shot[] captures =
        {
            new Shot("gi-crowd", "Assets/Samples/Gi Entities/0.2.0/Crowd/Crowd.unity"),
            new Shot("gi-hidden", "Assets/Samples/Gi Entities/0.2.0/Crowd/Crowd.unity"),
            new Shot("gi-stealth", "Assets/Samples/Gi Entities/0.2.0/Stealth/Stealth.unity"),
            new Shot("sa-crowd", "Showcase.unity")
        };
    }

    enum Stage { Open, Play, Render, ExitPlay }

    readonly Manifest manifest = new Manifest();
    readonly string output;
    int index;
    Stage stage;
    double deadline;
    string sceneError;
    string waitingFor;
    SubScene[] subScenes;
    Camera captureCamera;
    RenderTexture cameraTarget;
    RenderTexture previousCameraTarget;
    PanelSettings panel;
    RenderTexture panelTarget;
    Color previousPanelColor;
    bool previousPanelClear;
    int readyFrame;
    int cameraFrames;

    void CountRender(ScriptableRenderContext context, Camera camera)
    {
        if (camera == captureCamera)
            cameraFrames++;
    }

    StudioSceneCapture(string output) => this.output = output;

    public static void Run()
    {
        try
        {
            var output = Environment.GetEnvironmentVariable("STUDIO_CAPTURE_OUTPUT");
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || string.IsNullOrEmpty(output))
                throw new InvalidOperationException("Run on the licensed scratch project with -batchmode, a graphics device and STUDIO_CAPTURE_OUTPUT.");
            if (!EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
                throw new InvalidOperationException("Scene capture requires Studio's default Enter Play Mode settings.");
            output = Path.GetFullPath(output);
            var project = Directory.GetParent(Application.dataPath).FullName;
            if (output == project || output.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("Use an output directory outside the scratch project.");
            Directory.CreateDirectory(output);
            if (File.Exists(Path.Combine(output, "manifest.json")))
                throw new InvalidOperationException("Use a fresh output directory for scene capture.");
            new StudioSceneCapture(output).Start();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    void Start()
    {
        WriteManifest();
        EditorApplication.delayCall += BeginAfterStartup;
    }

    void BeginAfterStartup()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceived += RecordSceneError;
    }

    void RecordSceneError(string message, string _, LogType type)
    {
        if ((stage == Stage.Play || stage == Stage.Render) &&
            (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
            sceneError ??= message;
    }

    void Tick()
    {
        try
        {
            UpdateCapture();
        }
        catch (Exception error)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= RecordSceneError;
            Debug.LogError("Studio scene capture stopped before completing its report: " + error);
            EditorApplication.Exit(1);
        }
    }

    void UpdateCapture()
    {
        if (stage == Stage.ExitPlay)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying)
            {
                index++;
                stage = Stage.Open;
            }
            else if (EditorApplication.timeSinceStartup > deadline)
            {
                for (var remaining = index + 1; remaining < manifest.captures.Length; remaining++)
                {
                    manifest.captures[remaining].status = "failed";
                    manifest.captures[remaining].detail = "Unity did not leave Play Mode after the preceding scene.";
                }
                Finish(false);
            }
            return;
        }
        if (index == manifest.captures.Length)
        {
            Finish(manifest.captures.All(shot => shot.status == "captured"));
            return;
        }
        var shot = manifest.captures[index];
        try
        {
            if (stage == Stage.Open)
            {
                if (!EditorApplication.isCompiling && !EditorApplication.isUpdating)
                    Open(shot);
                return;
            }
            if (sceneError != null)
                throw new InvalidOperationException(sceneError);
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Still waiting for " + waitingFor + " in " + shot.scene);
            if (!EditorApplication.isPlaying)
                return;
            var scene = SceneManager.GetActiveScene();
            var camera = Camera.main;
            waitingFor = "the scene's Main Camera";
            if (scene.path != shot.scene || camera == null || camera.gameObject.scene != scene)
                return;
            if (stage == Stage.Play)
            {
                waitingFor = "game time to advance";
                if (Time.timeSinceLevelLoad < 1.5f || !SceneReady(scene, shot))
                    return;
                captureCamera = camera;
                previousCameraTarget = camera.targetTexture;
                cameraTarget = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
                Clear(cameraTarget);
                camera.targetTexture = cameraTarget;
                PreparePanel(scene, shot);
                cameraFrames = 0;
                RenderPipelineManager.endCameraRendering += CountRender;
                readyFrame = Time.frameCount;
                stage = Stage.Render;
                return;
            }
            waitingFor = "the warmed render targets";
            if (Time.frameCount - readyFrame < 5)
                return;
            if (camera != captureCamera)
                throw new InvalidOperationException("The scene's Main Camera changed while preparing the capture.");
            Capture(shot);
            shot.status = "captured";
            Debug.Log("Studio scene capture wrote " + shot.name + ".png from " + shot.camera + " at " + shot.gameSeconds + " s (" + shot.ui + ").");
        }
        catch (Exception error)
        {
            shot.status = "failed";
            shot.detail = error.Message;
            Debug.LogError("Studio scene capture failed for " + shot.name + ": " + error);
        }
        Advance();
    }

    void Open(Shot shot)
    {
        if (!shot.scene.StartsWith("Assets/", StringComparison.Ordinal))
        {
            const string folder = "Assets/Samples";
            var paths = AssetDatabase.IsValidFolder(folder)
                ? AssetDatabase.FindAssets("t:Scene", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(path => Path.GetFileName(path) == shot.scene && path.Contains("/Showcase and Crowd/")).ToArray()
                : Array.Empty<string>();
            if (paths.Length != 1)
                throw new FileNotFoundException("Expected one generated " + shot.scene + " under " + folder + ". Run ./s d in the scratch project.");
            shot.scene = paths[0];
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(shot.scene) == null)
            throw new FileNotFoundException("Run ./s d in the scratch project to generate " + shot.scene);
        EditorSceneManager.OpenScene(shot.scene, OpenSceneMode.Single);
        shot.status = "playing";
        WriteManifest();
        Debug.Log("Studio scene capture entering Play Mode for " + shot.scene);
        sceneError = null;
        waitingFor = "Play Mode";
        deadline = EditorApplication.timeSinceStartup + SceneTimeout;
        stage = Stage.Play;
        EditorApplication.EnterPlaymode();
    }

    bool SceneReady(Scene scene, Shot shot)
    {
        subScenes ??= InScene<SubScene>(scene).Where(subScene => subScene.isActiveAndEnabled && subScene.AutoLoadScene).ToArray();
        waitingFor = "the scene's streamed SubScenes";
        if (subScenes.Length != 0 && !ScenesStreamed(subScenes))
            return false;
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
            return false;
        var manager = world.EntityManager;
        if (shot.name == "sa-crowd")
        {
            using var rigs = manager.CreateEntityQuery(ComponentType.ReadOnly<SA.Rig>(), ComponentType.ReadOnly<SA.ClipState>());
            var count = rigs.CalculateEntityCount();
            waitingFor = "all 101 SA rigs, found " + count;
            return count == 101;
        }
        using var fields = manager.CreateEntityQuery(ComponentType.ReadOnly<Gi.Entities.GiFrame>(),
            ComponentType.ReadOnly<Gi.Entities.Presentation.GiFieldDrawStats>());
        waitingFor = "the Gi simulation and field draw";
        if (fields.CalculateEntityCount() != 1)
            return false;
        manager.CompleteAllTrackedJobs();
        var frame = fields.GetSingleton<Gi.Entities.GiFrame>();
        if (!frame.Alive || frame.Tick < 2)
            return false;
        var draw = fields.GetSingleton<Gi.Entities.Presentation.GiFieldDrawStats>();
        var wanted = shot.name != "gi-hidden";
        if (Gi.Entities.GiDebugConfig.DrawEnabled.Data != wanted)
        {
            if (!EditorApplication.ExecuteMenuItem("Gi/Toggle Game View Field Draw"))
                throw new InvalidOperationException("The field draw menu was unavailable.");
            return false;
        }
        var layer = shot.name == "gi-stealth" ? 1 : 0;
        if (Gi.Entities.GiDebugConfig.DrawLayer.Data != layer)
        {
            Gi.Entities.GiDebugConfig.DrawLayer.Data = layer;
            return false;
        }
        waitingFor = "the field layer, tiles=" + draw.DrawnTiles + " sources=" + draw.DrawnSources;
        if (wanted && (draw.Layer != layer || (draw.DrawnTiles == 0 && draw.DrawnSources == 0)) ||
            !wanted && (draw.DrawnTiles != 0 || draw.DrawnSources != 0))
            return false;
        Debug.Log("GI_VIEW " + shot.name + " tick=" + frame.Tick + " tiles=" + draw.DrawnTiles +
            " sources=" + draw.DrawnSources + " bindings=" + draw.DrawnBindings + " layer=" + draw.Layer +
            " shader=" + (Shader.Find("Hidden/Internal-Colored") != null));
        return true;
    }

    static IEnumerable<T> InScene<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>());

    static MonoBehaviour SceneComponent(Scene scene, string type) =>
        InScene<MonoBehaviour>(scene).SingleOrDefault(component => component != null && component.GetType().FullName == type);

    static bool ScenesStreamed(SubScene[] scenes)
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
            return false;
        var unmanaged = world.Unmanaged;
        foreach (var subScene in scenes)
        {
            var entity = SceneSystem.GetSceneEntity(unmanaged, subScene.SceneGUID);
            if (entity == Entity.Null || !SceneSystem.IsSceneLoaded(unmanaged, entity))
                return false;
        }
        return true;
    }

    void PreparePanel(Scene scene, Shot shot)
    {
        var settings = InScene<UIDocument>(scene).Where(document => document.isActiveAndEnabled)
            .Select(document => document.panelSettings)
            .Concat(InScene<PanelRenderer>(scene).Where(renderer => renderer.enabled).Select(renderer => renderer.panelSettings))
            .Where(value => value != null && value.targetTexture == null).Distinct().ToArray();
        if (settings.Length != 1)
        {
            if (settings.Length > 1)
                shot.ui = "camera-only (multiple screen panels)";
            return;
        }
        panelTarget = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
        Clear(panelTarget);
        panel = settings[0];
        previousPanelClear = panel.clearColor;
        previousPanelColor = panel.colorClearValue;
        panel.clearColor = true;
        panel.colorClearValue = Color.clear;
        panel.targetTexture = panelTarget;
    }

    static void Clear(RenderTexture target)
    {
        var previous = RenderTexture.active;
        try
        {
            RenderTexture.active = target;
            GL.Clear(false, true, Color.clear);
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }

    void Capture(Shot shot)
    {
        Texture2D image = null;
        Texture2D ui = null;
        try
        {
            Debug.Log("GI_FRAMES " + shot.name + " " + cameraFrames);
            if (shot.name.StartsWith("gi-"))
            {
                if (cameraFrames == 0)
                    throw new InvalidOperationException("No live SRP camera frames reached endCameraRendering.");
            }
            else
                captureCamera.Render();
            image = Read(cameraTarget, TextureFormat.RGB24);
            var pixels = image.GetPixels32();
            var colours = new HashSet<Color32>();
            for (var i = 0; i < pixels.Length && colours.Count < 16; i++)
                colours.Add(pixels[i]);
            var background = pixels.GroupBy(pixel => pixel).Max(group => group.Count());
            var foreground = pixels.Length - background;
            Debug.Log("GI_PIXELS " + shot.name + " foreground=" + foreground + " colours=" + colours.Count);
            if (shot.name == "gi-hidden" ? foreground != 0 : foreground < 100)
            {
                File.WriteAllBytes(Path.Combine(output, "rejected-" + shot.name + ".png"), image.EncodeToPNG());
                throw new InvalidOperationException("Unexpected pixel count for the field visibility setting: " + foreground);
            }
            if (panelTarget != null)
            {
                ui = Read(panelTarget, TextureFormat.RGBA32);
                var overlay = ui.GetPixels32();
                if (Composite(pixels, overlay))
                {
                    image.SetPixels32(pixels);
                    image.Apply(false);
                    shot.ui = "live UI Toolkit panel";
                }
                else
                    shot.ui = "camera-only (panel rendered transparent)";
            }
            var png = image.EncodeToPNG();
            if (png == null || png.Length == 0)
                throw new IOException("Unity could not encode the camera image.");
            var path = Path.Combine(output, shot.name + ".png");
            using (var file = File.Open(path + ".tmp", FileMode.CreateNew))
                file.Write(png, 0, png.Length);
            File.Move(path + ".tmp", path);
            shot.camera = captureCamera.name;
            shot.gameSeconds = Time.timeSinceLevelLoad;
        }
        finally
        {
            if (image != null) Object.DestroyImmediate(image);
            if (ui != null) Object.DestroyImmediate(ui);
        }
    }

    static Texture2D Read(RenderTexture target, TextureFormat format)
    {
        var previous = RenderTexture.active;
        var image = new Texture2D(Width, Height, format, false);
        try
        {
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            image.Apply(false);
            return image;
        }
        catch
        {
            Object.DestroyImmediate(image);
            throw;
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }

    static bool Composite(Color32[] camera, Color32[] panel)
    {
        var visible = false;
        for (var i = 0; i < camera.Length; i++)
        {
            var overlay = panel[i];
            if (overlay.a == 0)
                continue;
            visible = true;
            var background = camera[i];
            var foreground = overlay.a;
            var remaining = 255 - foreground;
            camera[i] = new Color32((byte)((background.r * remaining + overlay.r * foreground + 127) / 255),
                (byte)((background.g * remaining + overlay.g * foreground + 127) / 255),
                (byte)((background.b * remaining + overlay.b * foreground + 127) / 255), 255);
        }
        return visible;
    }

    void Advance()
    {
        RenderPipelineManager.endCameraRendering -= CountRender;
        if (captureCamera != null)
        {
            captureCamera.targetTexture = previousCameraTarget;
            captureCamera = null;
        }
        if (cameraTarget != null)
        {
            RenderTexture.ReleaseTemporary(cameraTarget);
            cameraTarget = null;
        }
        if (panel != null)
        {
            panel.targetTexture = null;
            panel.clearColor = previousPanelClear;
            panel.colorClearValue = previousPanelColor;
            panel = null;
        }
        if (panelTarget != null)
        {
            RenderTexture.ReleaseTemporary(panelTarget);
            panelTarget = null;
        }
        subScenes = null;
        stage = Stage.ExitPlay;
        deadline = EditorApplication.timeSinceStartup + ExitTimeout;
        WriteManifest();
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying)
            EditorApplication.ExitPlaymode();
    }

    void Finish(bool complete)
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= RecordSceneError;
        manifest.status = complete ? "complete" : "failed";
        WriteManifest();
        Debug.Log("Studio scene capture finished with " + manifest.captures.Count(shot => shot.status == "captured") +
            " of " + manifest.captures.Length + " images in " + output);
        EditorApplication.Exit(complete ? 0 : 1);
    }

    void WriteManifest()
    {
        var path = Path.Combine(output, "manifest.json");
        File.WriteAllText(path + ".tmp", JsonUtility.ToJson(manifest, true) + "\n");
        File.Move(path + ".tmp", path, true);
    }
}
