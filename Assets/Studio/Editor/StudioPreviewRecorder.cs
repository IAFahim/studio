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

namespace Studio.Editor
{
    public sealed class StudioPreviewRecorder
    {
        const int Oversampling = 4;
        const int GameFramesPerSecond = 60;
        const int GameFramesPerPreviewFrame = GameFramesPerSecond / StudioPreview.FramesPerSecond;
        const float WarmUpSeconds = 1.5f;
        const double SceneTimeout = 180;
        const string ScreenshotFolder = "Logs/previews";

        struct Target
        {
            public string Scene;
            public string Preview;
        }

        struct Screen
        {
            public PanelSettings Settings;
            public RenderTexture Texture;
        }

        readonly Queue<Target> targets;
        readonly List<string> failures = new List<string>();
        readonly List<Screen> screens = new List<Screen>();
        Target target;
        bool recording;
        double deadline;
        float startTime;
        int nextFrame;
        int firstGameFrame;
        Texture2D sheet;
        RenderTexture world;

        StudioPreviewRecorder(IEnumerable<Target> targets) => this.targets = new Queue<Target>(targets);

        public static void RecordAllThenQuit()
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.LogError("STUDIO_PREVIEW Run ./s p, which records in batch mode with a graphics device.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            var only = Environment.GetEnvironmentVariable("STUDIO_PREVIEW_ONLY");
            var chosen = All().Where(candidate => string.IsNullOrEmpty(only) ||
                only.Split(',').Any(part => candidate.Preview.IndexOf(part.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            if (chosen.Count == 0)
            {
                Debug.LogError("STUDIO_PREVIEW No built demo scene matches. Run ./s d first.");
                EditorApplication.Exit(1);
                return;
            }

            Directory.CreateDirectory(StudioPreview.Folder);
            Directory.CreateDirectory(ScreenshotFolder);
            var recorder = new StudioPreviewRecorder(chosen);
            EditorApplication.delayCall += () => EditorApplication.update += recorder.Tick;
        }

        static IEnumerable<Target> All()
        {
            if (StudioShowcaseBuilder.IsBuilt)
                yield return new Target { Scene = StudioShowcaseBuilder.ScenePath, Preview = StudioPreview.PathOf("studio", StudioShowcaseBuilder.ScenePath) };
            foreach (var demo in StudioDemos.All(StudioSettings.LoadOrCreate()))
                foreach (var scene in demo.Scenes)
                    yield return new Target { Scene = scene, Preview = StudioPreview.PathOf(demo.Library, scene) };
        }

        void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!recording)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (targets.Count == 0) Finish();
                else Open(targets.Dequeue());
                return;
            }

            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("The scene was not ready in time.");
                if (EditorApplication.isPlaying) Record();
            }
            catch (Exception error)
            {
                failures.Add(target.Scene + ": " + error.Message);
                Debug.LogError("STUDIO_PREVIEW Could not record " + target.Scene + ". " + error);
                Close();
            }
        }

        void Open(Target next)
        {
            target = next;
            recording = true;
            startTime = -1f;
            nextFrame = 0;
            deadline = EditorApplication.timeSinceStartup + SceneTimeout;
            EditorSceneManager.OpenScene(target.Scene);
            EditorApplication.EnterPlaymode();
        }

        void Record()
        {
            if (startTime < 0f)
            {
                if (Camera.main == null || !SubScenesLoaded()) return;
                Time.captureFramerate = GameFramesPerSecond;
                world = Surface(24);
                AttachScreens();
                sheet = new Texture2D(StudioPreview.FrameWidth * StudioPreview.Columns, StudioPreview.FrameHeight * StudioPreview.Rows, TextureFormat.RGB24, false);
                startTime = Time.time;
                firstGameFrame = Time.frameCount + Mathf.CeilToInt(WarmUpSeconds * GameFramesPerSecond);
                return;
            }

            if (Time.frameCount < firstGameFrame + nextFrame * GameFramesPerPreviewFrame) return;
            AttachScreens();
            DrawFrame(nextFrame++);
            if (nextFrame < StudioPreview.Frames) return;
            Save();
            Debug.Log("STUDIO_PREVIEW Recorded " + target.Preview);
            Close();
        }

        static bool SubScenesLoaded()
        {
            var subScenes = Object.FindObjectsByType<SubScene>(FindObjectsInactive.Exclude).Where(subScene => subScene.AutoLoadScene).ToArray();
            if (subScenes.Length == 0) return true;
            var defaultWorld = World.DefaultGameObjectInjectionWorld;
            if (defaultWorld == null || !defaultWorld.IsCreated) return false;
            foreach (var subScene in subScenes)
            {
                var entity = SceneSystem.GetSceneEntity(defaultWorld.Unmanaged, subScene.SceneGUID);
                if (entity == Entity.Null || !SceneSystem.IsSceneLoaded(defaultWorld.Unmanaged, entity)) return false;
            }

            return true;
        }

        void AttachScreens()
        {
            var settings = Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude).Select(document => document.panelSettings)
                .Concat(Object.FindObjectsByType<PanelRenderer>(FindObjectsInactive.Exclude).Select(renderer => renderer.panelSettings))
                .Where(found => found != null && found.targetTexture == null).Distinct();
            foreach (var found in settings.ToList())
            {
                var texture = Surface(24);
                found.clearColor = true;
                found.colorClearValue = Color.clear;
                found.targetTexture = texture;
                screens.Add(new Screen { Settings = found, Texture = texture });
            }

            screens.Sort((a, b) => a.Settings.sortingOrder.CompareTo(b.Settings.sortingOrder));
        }

        static RenderTexture Surface(int depth)
        {
            var surface = new RenderTexture(StudioPreview.FrameWidth * Oversampling, StudioPreview.FrameHeight * Oversampling, depth, RenderTextureFormat.ARGB32);
            surface.Create();
            var previous = RenderTexture.active;
            RenderTexture.active = surface;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = previous;
            return surface;
        }

        void DrawFrame(int frame)
        {
            var camera = Camera.main;
            if (camera == null) throw new InvalidOperationException("The scene has no Main Camera.");
            var previousTarget = camera.targetTexture;
            camera.targetTexture = world;
            camera.Render();
            camera.targetTexture = previousTarget;

            if (frame == StudioPreview.Frames / 2) SaveScreenshot();
            var pixels = Flatten(Oversampling);
            var column = frame % StudioPreview.Columns;
            var row = StudioPreview.Rows - 1 - frame / StudioPreview.Columns;
            sheet.SetPixels32(column * StudioPreview.FrameWidth, row * StudioPreview.FrameHeight, StudioPreview.FrameWidth, StudioPreview.FrameHeight, pixels);
        }

        void SaveScreenshot()
        {
            var screenshot = new Texture2D(world.width, world.height, TextureFormat.RGB24, false);
            screenshot.SetPixels32(Flatten(1));
            screenshot.Apply(false);
            File.WriteAllBytes(ScreenshotFolder + "/" + Path.GetFileNameWithoutExtension(target.Preview) + ".png", screenshot.EncodeToPNG());
            Object.DestroyImmediate(screenshot);
        }

        Color32[] Flatten(int shrink)
        {
            var pixels = Read(world, shrink);
            foreach (var screen in screens) Cover(pixels, Read(screen.Texture, shrink));
            return pixels;
        }

        static Color32[] Read(RenderTexture source, int shrink)
        {
            if (shrink > 1)
            {
                var half = RenderTexture.GetTemporary(source.width / 2, source.height / 2, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, half);
                var smaller = Read(half, shrink / 2);
                RenderTexture.ReleaseTemporary(half);
                return smaller;
            }

            var previous = RenderTexture.active;
            RenderTexture.active = source;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            RenderTexture.active = previous;
            var pixels = copy.GetPixels32();
            Object.DestroyImmediate(copy);
            return pixels;
        }

        static void Cover(Color32[] below, Color32[] above)
        {
            for (var i = 0; i < below.Length; i++)
            {
                var keep = 255 - above[i].a;
                below[i] = new Color32(Blend(below[i].r, above[i].r, keep), Blend(below[i].g, above[i].g, keep), Blend(below[i].b, above[i].b, keep), 255);
            }
        }

        static byte Blend(byte below, byte above, int keep) => (byte)Math.Min(255, above + (below * keep + 127) / 255);

        void Save()
        {
            sheet.Apply(false);
            File.WriteAllBytes(target.Preview, sheet.EncodeToJPG(80));
        }

        void Close()
        {
            foreach (var screen in screens)
            {
                if (screen.Settings != null) screen.Settings.targetTexture = null;
                Object.DestroyImmediate(screen.Texture);
            }

            screens.Clear();
            if (world != null) Object.DestroyImmediate(world);
            if (sheet != null) Object.DestroyImmediate(sheet);
            Time.captureFramerate = 0;
            recording = false;
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }

        void Finish()
        {
            EditorApplication.update -= Tick;
            AssetDatabase.Refresh();
            foreach (var path in Directory.GetFiles(StudioPreview.Folder, "*.jpg").Select(file => file.Replace('\\', '/')))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.npotScale == TextureImporterNPOTScale.None && !importer.mipmapEnabled) continue;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            Debug.Log("STUDIO_PREVIEW Finished with " + failures.Count + " failures." + string.Concat(failures.Select(failure => "\n" + failure)));
            EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }
    }
}
