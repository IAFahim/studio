using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Studio.AnimationLab.Editor;
using Unity.Entities;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    [Serializable]
    public sealed class StudioPreviewStep
    {
        public float At;
        public string Keys = "";
        public bool Pointer;
        public float X;
        public float Y;
        public bool Press;
    }

    [Serializable]
    public sealed class StudioPreviewShot
    {
        public string Preview;
        public string Field;
        public string Background;
        public float Zoom = 1f;
        public float ShiftX;
        public float ShiftY;
        public int Width = 1280;
        public float Start = 1f;
        public float Seconds = 4f;
        public float CropX;
        public float CropY;
        public float CropWidth = 1f;
        public List<StudioPreviewStep> Steps = new List<StudioPreviewStep>();
    }

    [Serializable]
    public sealed class StudioPreviewShots
    {
        public const string AssetPath = "eng/preview-shots.json";
        public List<StudioPreviewShot> Shots = new List<StudioPreviewShot>();

        public static StudioPreviewShots Load() =>
            File.Exists(AssetPath) ? JsonUtility.FromJson<StudioPreviewShots>(File.ReadAllText(AssetPath)) : new StudioPreviewShots();

        public StudioPreviewShot For(string preview)
        {
            var name = Path.GetFileNameWithoutExtension(preview);
            return Shots.FirstOrDefault(shot => shot.Preview == name) ?? new StudioPreviewShot { Preview = name };
        }
    }

    public sealed class StudioPreviewRecorder
    {
        const int GameFramesPerSecond = 60;
        const double SceneTimeout = 180;
        const int LeastMovingPixels = 60;

        struct Target
        {
            public string Scene;
            public string Preview;
        }

        readonly Queue<Target> targets;
        readonly StudioPreviewShots shots = StudioPreviewShots.Load();
        readonly List<string> failures = new List<string>();
        Target target;
        StudioPreviewShot shot;
        StudioPreviewField field;
        bool recording;
        double deadline;
        float startTime;
        int lastGameFrame;
        int nextFrame;
        readonly Action<RenderTexture, int, Vector2, bool, bool> render = GameRenderer();
        RenderTexture game;
        AsyncOperation loading;
        Texture2D sheet;
        byte[] screenshotBytes;
        Color32[] firstPixels;
        int mostMoving;
        Keyboard keyboard;
        Mouse mouse;
        InputSettings projectInput;
        InputSettings recordingInput;

        StudioPreviewRecorder(IEnumerable<Target> targets) => this.targets = new Queue<Target>(targets);

        public static void RecordAllThenQuit()
        {
            if (!Application.isBatchMode)
            {
                Debug.LogError("STUDIO_PREVIEW Use ./s p in a closed checkout. Recording enters Play mode.");
                EditorApplication.Exit(1);
                return;
            }

            var filter = PreviewFilter(Environment.GetEnvironmentVariable("STUDIO_PREVIEW_ONLY"));
            var chosen = All().Where(candidate => filter(candidate.Preview)).ToList();
            if (chosen.Count == 0)
            {
                Debug.LogError("STUDIO_PREVIEW No built demo scene matches. Run ./s d first.");
                EditorApplication.Exit(1);
                return;
            }

            Directory.CreateDirectory(StudioPreview.Folder);
            var recorder = new StudioPreviewRecorder(chosen);
            EditorApplication.delayCall += () => EditorApplication.update += recorder.Tick;
        }

        internal static Func<string, bool> PreviewFilter(string only)
        {
            if (string.IsNullOrEmpty(only)) return _ => true;
            var terms = only.Split(',').Select(part => part.Trim()).Where(part => part.Length != 0).ToArray();
            return preview => terms.Any(part => preview.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0);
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
            try
            {
                if (!recording)
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    if (targets.Count == 0) Finish();
                    else Open(targets.Dequeue());
                    return;
                }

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
            shot = shots.For(target.Preview);
            if (shot.Zoom <= 0f || shot.Width < StudioPreview.FrameWidth || shot.Seconds <= 0f || shot.Start < 0f ||
                shot.CropWidth <= 0f || shot.CropX < 0f || shot.CropY < 0f ||
                shot.CropX + shot.CropWidth > 1f || shot.CropY + shot.CropWidth > 1f)
                throw new InvalidDataException("Invalid shot for " + shot.Preview);
            screenshotBytes = null;
            recording = true;
            startTime = -1f;
            nextFrame = 0;
            lastGameFrame = -1;
            mostMoving = 0;
            firstPixels = null;
            deadline = EditorApplication.timeSinceStartup + SceneTimeout;
            loading = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        void Record()
        {
            if (loading == null)
            {
                Time.captureFramerate = GameFramesPerSecond;
                loading = EditorSceneManager.LoadSceneAsyncInPlayMode(target.Scene, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
            if (!loading.isDone || Time.frameCount == lastGameFrame) return;
            lastGameFrame = Time.frameCount;
            if (startTime < 0f)
            {
                if (Camera.main == null || !SubScenesLoaded()) return;
                game = new RenderTexture(shot.Width, shot.Width * StudioPreview.FrameHeight / StudioPreview.FrameWidth, 24, RenderTextureFormat.ARGB32);
                if (!game.Create()) throw new InvalidOperationException("Cannot create a preview render texture. Run with graphics enabled.");
                sheet = new Texture2D(StudioPreview.FrameWidth * StudioPreview.Columns, StudioPreview.FrameHeight * StudioPreview.Rows, TextureFormat.RGB24, false);
                Debug.Log($"STUDIO_PREVIEW Drawing {shot.Preview} display {Screen.width}x{Screen.height} camera {Camera.main.pixelWidth}x{Camera.main.pixelHeight} target {game.width}x{game.height}");
                if (!string.IsNullOrEmpty(shot.Background))
                {
                    if (!ColorUtility.TryParseHtmlString(shot.Background, out var color))
                        throw new InvalidDataException("Invalid background for " + shot.Preview);
                    Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    Camera.main.backgroundColor = color;
                }
                field = string.IsNullOrEmpty(shot.Field) ? null : new StudioPreviewField(shot.Field);
                if (shot.Steps.Count > 0) ConnectInput();
                startTime = Time.time + shot.Start;
                DrawFrame(-1);
                return;
            }

            var time = Time.time - startTime;
            if (keyboard != null) SendInput(time);
            if (time < 0f)
            {
                if (time >= -0.12f) DrawFrame(-1);
                return;
            }
            if (time < nextFrame * shot.Seconds / StudioPreview.Frames) return;
            if (nextFrame == 0 && target.Scene == AnimationStageBuilder.Scene)
                AnimationStageBuilder.PlayPreview(shot.Seconds);
            DrawFrame(nextFrame++);
            if (nextFrame < StudioPreview.Frames) return;
            if (mostMoving < LeastMovingPixels) throw new InvalidOperationException("Nothing moved in the preview. Change its shot in " + StudioPreviewShots.AssetPath + ".");
            sheet.Apply(false);
            File.WriteAllBytes(target.Preview, sheet.EncodeToJPG(80));
            File.WriteAllBytes(Path.Combine(StudioPreview.Folder, shot.Preview + ".png"), screenshotBytes);
            Debug.Log("STUDIO_PREVIEW Recorded " + target.Preview + " (" + mostMoving + " pixels moved)");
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

        void ConnectInput()
        {
            projectInput = InputSystem.settings;
            recordingInput = Object.Instantiate(projectInput);
            recordingInput.hideFlags = HideFlags.HideAndDontSave;
            recordingInput.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            recordingInput.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if (projectInput.hideFlags == HideFlags.HideAndDontSave)
            {
                projectInput = Object.Instantiate(projectInput);
                projectInput.hideFlags = HideFlags.HideAndDontSave;
            }
            InputSystem.settings = recordingInput;
            keyboard = InputSystem.AddDevice<Keyboard>("Studio preview keyboard");
            mouse = InputSystem.AddDevice<Mouse>("Studio preview mouse");
        }

        void SendInput(float time)
        {
            var keys = shot.Steps.LastOrDefault(step => !step.Pointer && step.At <= time)?.Keys ?? "";
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(key => (Key)Enum.Parse(typeof(Key), key, true)).ToArray()));
            if (!PointerAt(time, out var place, out var pressed)) return;
            var state = new MouseState { position = new Vector2(place.x * Screen.width, (1f - place.y) * Screen.height) };
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, pressed));
        }

        bool PointerAt(float time, out Vector2 place, out bool pressed)
        {
            place = default;
            pressed = false;
            var steps = shot.Steps.Where(step => step.Pointer).ToList();
            if (steps.Count == 0) return false;
            var before = steps.LastOrDefault(step => step.At <= time) ?? steps[0];
            var after = steps.FirstOrDefault(step => step.At > time) ?? before;
            pressed = before.At <= time && before.Press;
            var share = after.At > before.At ? Mathf.SmoothStep(0f, 1f, (time - before.At) / (after.At - before.At)) : 0f;
            place = Vector2.Lerp(new Vector2(before.X, before.Y), new Vector2(after.X, after.Y), share);
            return true;
        }

        static Action<RenderTexture, int, Vector2, bool, bool> GameRenderer()
        {
            var method = typeof(EditorGUIUtility).GetMethod("RenderPlayModeViewCamerasInternal",
                BindingFlags.Static | BindingFlags.NonPublic, null,
                new[] { typeof(RenderTexture), typeof(int), typeof(Vector2), typeof(bool), typeof(bool) }, null);
            if (method == null) throw new MissingMethodException("This Editor has no compatible Game view renderer.");
            return (Action<RenderTexture, int, Vector2, bool, bool>)method.CreateDelegate(typeof(Action<RenderTexture, int, Vector2, bool, bool>));
        }

        void DrawFrame(int frame)
        {
            bool hasPointer = PointerAt(Time.time - startTime, out var place, out var pressed);
            var position = hasPointer ? new Vector2(place.x * game.width, place.y * game.height) : new Vector2(-1, -1);
            var active = RenderTexture.active;
            var camera = Camera.main;
            var previous = camera.targetTexture;
            var reframe = shot.Zoom != 1f || shot.ShiftX != 0f || shot.ShiftY != 0f;
            try
            {
                camera.targetTexture = game;
                if (reframe)
                {
                    var projection = camera.projectionMatrix;
                    projection.m00 *= shot.Zoom;
                    projection.m11 *= shot.Zoom;
                    if (camera.orthographic)
                    {
                        projection.m03 += shot.ShiftX * 2f;
                        projection.m13 += shot.ShiftY * 2f;
                    }
                    else
                    {
                        projection.m02 -= shot.ShiftX * 2f;
                        projection.m12 -= shot.ShiftY * 2f;
                    }
                    camera.projectionMatrix = projection;
                }
                if (frame >= 0) field?.Capture(camera, (float)frame / StudioPreview.Frames);
                camera.Render();
                if (SystemInfo.graphicsUVStartsAtTop)
                {
                    var upright = RenderTexture.GetTemporary(game.width, game.height, 0, game.format);
                    try
                    {
                        Graphics.Blit(game, upright, new Vector2(1f, -1f), Vector2.up);
                        Graphics.Blit(upright, game);
                    }
                    finally
                    {
                        RenderTexture.ReleaseTemporary(upright);
                    }
                }
                render(game, 0, position, false, true);
            }
            finally
            {
                camera.targetTexture = previous;
                if (reframe) camera.ResetProjectionMatrix();
                RenderTexture.active = active;
            }
            if (frame < 0) return;
            if (frame == StudioPreview.Frames / 2) SaveScreenshot(game);
            var pixels = Read(game, StudioPreview.FrameWidth, StudioPreview.FrameHeight);
            var column = frame % StudioPreview.Columns;
            var row = StudioPreview.Rows - 1 - frame / StudioPreview.Columns;
            if (firstPixels == null) firstPixels = pixels;
            mostMoving = Math.Max(mostMoving, Moving(firstPixels, pixels));
            if (hasPointer) pixels = WithPointer(pixels, place, pressed);
            sheet.SetPixels32(column * StudioPreview.FrameWidth, row * StudioPreview.FrameHeight, StudioPreview.FrameWidth, StudioPreview.FrameHeight, pixels);
        }

        static int Moving(Color32[] before, Color32[] after)
        {
            var moving = 0;
            for (var i = 0; i < before.Length; i++)
                if (Math.Abs(before[i].r - after[i].r) + Math.Abs(before[i].g - after[i].g) + Math.Abs(before[i].b - after[i].b) > 60) moving++;
            return moving;
        }

        Color32[] WithPointer(Color32[] pixels, Vector2 place, bool pressed)
        {
            var marked = (Color32[])pixels.Clone();
            var centre = new Vector2((place.x - shot.CropX) / shot.CropWidth * StudioPreview.FrameWidth, (1f - (place.y - shot.CropY) / shot.CropWidth) * StudioPreview.FrameHeight);
            var radius = pressed ? 5f : 7f;
            for (var y = Mathf.Max(0, (int)(centre.y - 10f)); y < Mathf.Min(StudioPreview.FrameHeight, centre.y + 10f); y++)
                for (var x = Mathf.Max(0, (int)(centre.x - 10f)); x < Mathf.Min(StudioPreview.FrameWidth, centre.x + 10f); x++)
                {
                    var distance = Vector2.Distance(centre, new Vector2(x, y));
                    var index = y * StudioPreview.FrameWidth + x;
                    if (distance < radius + 1.5f) marked[index] = Color32.Lerp(marked[index], new Color32(0, 0, 0, 255), 0.6f);
                    if (distance < radius) marked[index] = Color32.Lerp(marked[index], new Color32(255, 255, 255, 255), pressed ? 1f : 0.75f);
                }

            return marked;
        }

        Color32[] Read(RenderTexture game, int width, int height)
        {
            var previous = RenderTexture.active;
            var sharp = RenderTexture.GetTemporary(new RenderTextureDescriptor(game.width, game.height, RenderTextureFormat.ARGB32, 0) { useMipMap = true, autoGenerateMips = false, sRGB = game.sRGB });
            RenderTexture small = null;
            Texture2D copy = null;
            Color32[] pixels;
            try
            {
                sharp.filterMode = FilterMode.Trilinear;
                Graphics.Blit(game, sharp);
                sharp.GenerateMips();
                small = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 0) { sRGB = game.sRGB });
                var bottom = SystemInfo.graphicsUVStartsAtTop ? shot.CropY : 1f - shot.CropY - shot.CropWidth;
                Graphics.Blit(sharp, small, new Vector2(shot.CropWidth, SystemInfo.graphicsUVStartsAtTop ? -shot.CropWidth : shot.CropWidth),
                    new Vector2(shot.CropX, SystemInfo.graphicsUVStartsAtTop ? bottom + shot.CropWidth : bottom));
                RenderTexture.active = small;
                copy = new Texture2D(width, height, TextureFormat.RGB24, false);
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels = copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                if (copy != null) Object.DestroyImmediate(copy);
                if (small != null) RenderTexture.ReleaseTemporary(small);
                RenderTexture.ReleaseTemporary(sharp);
            }

            field?.Draw(pixels, width, height, shot);
            return pixels;
        }

        void SaveScreenshot(RenderTexture game)
        {
            var width = Mathf.RoundToInt(shot.Width * shot.CropWidth);
            var height = width * StudioPreview.FrameHeight / StudioPreview.FrameWidth;
            var screenshot = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                screenshot.SetPixels32(Read(game, width, height));
                screenshotBytes = screenshot.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(screenshot);
            }
        }

        void Close()
        {
            recording = false;
            try
            {
                if (sheet != null) Object.DestroyImmediate(sheet);
                if (game != null)
                {
                    game.Release();
                    Object.DestroyImmediate(game);
                }
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                if (recordingInput != null && projectInput != null) InputSystem.settings = projectInput;
            }
            finally
            {
                keyboard = null;
                mouse = null;
                projectInput = null;
                recordingInput = null;
                Time.captureFramerate = 0;
                if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
            }
        }

        void Finish()
        {
            EditorApplication.update -= Tick;
            Debug.Log("STUDIO_PREVIEW Finished with " + failures.Count + " failures." + string.Concat(failures.Select(failure => "\n" + failure)));
            EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }
    }
}
