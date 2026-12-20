using System;
using System.IO;
using System.Reflection;
using Needle;
using Needle.Samples;
using Needle.Samples.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class NeedleSpeakCapture
{
    const string RunKey = "Needle.Speak.Capture.Output";
    const string DeadlineKey = "Needle.Speak.Capture.Deadline";
    const string Line = "Hello, traveller. This voice runs locally.";
    const int FrameWidth = 400;
    const int FrameHeight = 224;
    const int Columns = 5;
    const int Rows = 8;
    const int FrameCount = Columns * Rows;
    const int CaptureWidth = 640;
    const int CaptureHeight = 358;
    const double Seconds = 4;
    const double WarmupSeconds = 6;
    const double MaximumLateness = 8;

    public static void Run()
    {
        EditorApplication.delayCall += () => EditorApplication.delayCall += Begin;
    }

    static void Begin()
    {
        try
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Use a graphics-enabled batch Editor and keep audio playback enabled.");
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, "-needleSpeakOutput");
            if (index < 0 || index + 1 >= arguments.Length || !Path.IsPathRooted(arguments[index + 1]))
                throw new ArgumentException("Pass an absolute directory with -needleSpeakOutput.");
            var output = Path.GetFullPath(arguments[index + 1]);
            Directory.CreateDirectory(output);
            foreach (var file in new[] { "needle-speak.jpg", "needle-speak.png", "manifest.json" })
                if (File.Exists(Path.Combine(output, file)))
                    throw new IOException("Choose a fresh capture directory. Already exists: " + file);

            SpeakSetup.Open();
            var scene = SceneManager.GetActiveScene();
            var panel = Object.FindAnyObjectByType<SpeakPanel>();
            if (!scene.path.EndsWith("/Speak.unity", StringComparison.Ordinal) || panel == null || panel.Speaker == null)
                throw new InvalidOperationException("The imported Speak sample could not build and open.");
            panel.Line = Line;
            panel.Speaker.SayOnStart = string.Empty;
            panel.Speaker.Output.mute = true;
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Could not save the isolated capture scene.");

            SessionState.SetString(RunKey, output);
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 120f);
            ResumeCapture();
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    [InitializeOnLoadMethod]
    static void ResumeCapture()
    {
        var output = SessionState.GetString(RunKey, string.Empty);
        if (!string.IsNullOrEmpty(output))
        {
            var capture = new Capture(output);
            EditorApplication.update += capture.Tick;
        }
    }

    static void Fail(Exception error)
    {
        SessionState.EraseString(RunKey);
        SessionState.EraseFloat(DeadlineKey);
        Debug.LogError("NEEDLE_SPEAK_CAPTURE " + error);
        EditorApplication.Exit(1);
    }

    sealed class Capture
    {
        readonly string directory;
        Camera camera;
        NeedleSpeaker speaker;
        RenderTexture game;
        Texture2D sheet;
        Color32[] still;
        Action<RenderTexture, int, Vector2, bool, bool> render;
        Color32[] first;
        double start;
        double warmupUntil;
        double nextWarmup;
        int warmupFrames;
        float clipSeconds;
        int frame;
        int lastGameFrame = -1;
        int speakingFrames;
        bool replay, heardReplay;
        int consoleErrors;
        bool logging;
        int readyFrames;
        int maxChanged;
        double maxDelay;
        double nextSample;

        public Capture(string directory) => this.directory = directory;

        public void Tick()
        {
            try
            {
                var now = EditorApplication.timeSinceStartup;
                if (now > SessionState.GetFloat(DeadlineKey, 0))
                    throw new TimeoutException("The Speak panel did not become ready and finish recording in 120 seconds.");

                if (!EditorApplication.isPlaying) return;
                EditorApplication.QueuePlayerLoopUpdate();
                if (Time.frameCount == lastGameFrame) return;
                lastGameFrame = Time.frameCount;

                if (speaker == null) speaker = Object.FindAnyObjectByType<NeedleSpeaker>();
                if (speaker == null) return;
                if (!string.IsNullOrEmpty(speaker.Error)) throw new InvalidOperationException(speaker.Error);
                if (!speaker.IsReady) return;

                if (!logging)
                {
                    logging = true;
                    Application.logMessageReceived += (message, trace, type) =>
                    {
                        if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) consoleErrors++;
                    };
                }
                if (game == null) InitializeRendering();
                if (frame == FrameCount)
                {
                    if (replay && speaker.IsSpeaking) heardReplay = true;
                    if (!replay && now - start >= 8 && !speaker.IsSpeaking)
                    {
                        speaker.Say(Line);
                        replay = true;
                    }
                    if (now - start < 20.1) return;
                    if (!heardReplay || consoleErrors != 0) throw new InvalidOperationException("Repeat playback=" + heardReplay + " console errors=" + consoleErrors);
                    Debug.Log("NEEDLE_SPEAK_AUDIT replayed and observed " + (now - start) + " seconds without runtime errors.");
                    Finish();
                    return;
                }
                if (start == 0)
                {
                    WarmRenderer(now);
                    return;
                }

                var due = nextSample > 0 ? nextSample : start;
                if (now < due) return;
                var delay = now - due;
                if (delay > MaximumLateness) throw new TimeoutException("The warmed Game View missed the capture cadence by " + delay.ToString("F3") + " s.");
                maxDelay = Math.Max(maxDelay, delay);

                if (frame >= 10 && speakingFrames == 0 && !speaker.IsSpeaking) return;
                nextSample = now + Seconds / FrameCount;
                DrawFrame();
                if (frame == 3) speaker.Say(Line);

            }
            catch (Exception error)
            {
                Dispose();
                Fail(error);
            }
        }

        void InitializeRendering()
        {
            camera = Camera.main;
            if (camera == null) throw new InvalidOperationException("Speak has no main camera.");
            Application.runInBackground = true;
            var method = typeof(EditorGUIUtility).GetMethod("RenderPlayModeViewCamerasInternal",
                BindingFlags.Static | BindingFlags.NonPublic, null,
                new[] { typeof(RenderTexture), typeof(int), typeof(Vector2), typeof(bool), typeof(bool) }, null);
            if (method == null) throw new MissingMethodException("Unity has no compatible Game View renderer.");
            render = (Action<RenderTexture, int, Vector2, bool, bool>)method.CreateDelegate(typeof(Action<RenderTexture, int, Vector2, bool, bool>));
            game = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
            if (!game.Create()) throw new InvalidOperationException("Could not create the Game View render texture.");
            sheet = new Texture2D(FrameWidth * Columns, FrameHeight * Rows, TextureFormat.RGB24, false);
        }

        void WarmRenderer(double now)
        {
            if (now < nextWarmup) return;
            RenderPanel();
            ReadFrame(FrameWidth, FrameHeight);
            if (warmupFrames == 0) ReadFrame(CaptureWidth, CaptureHeight);

            now = EditorApplication.timeSinceStartup;
            if (warmupFrames++ == 0) warmupUntil = now + WarmupSeconds;
            nextWarmup = now + 0.1;
            if (now < warmupUntil || warmupFrames < 6) return;

            start = now;
            Debug.Log("NEEDLE_SPEAK_CAPTURE Warmed the Game View for " + warmupFrames + " frames.");
        }

        void RenderPanel()
        {
            var active = RenderTexture.active;
            var previous = camera.targetTexture;
            try
            {
                camera.targetTexture = game;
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

                render(game, 0, new Vector2(-1f, -1f), false, true);
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
            }
        }

        void DrawFrame()
        {
            RenderPanel();
            var pixels = ReadFrame(FrameWidth, FrameHeight);
            var column = frame % Columns;
            var row = Rows - 1 - frame / Columns;
            sheet.SetPixels32(column * FrameWidth, row * FrameHeight, FrameWidth, FrameHeight, pixels);
            first ??= pixels;
            var changed = 0;
            for (var i = 0; i < pixels.Length; i++)
                if (Math.Abs(pixels[i].r - first[i].r) + Math.Abs(pixels[i].g - first[i].g) + Math.Abs(pixels[i].b - first[i].b) > 45)
                    changed++;
            maxChanged = Math.Max(maxChanged, changed);

            if (!speaker.IsBusy) readyFrames++;
            if (speaker.IsSpeaking && speaker.CurrentLine == Line)
            {
                speakingFrames++;
                if (still == null)
                {
                    clipSeconds = CheckClip(speaker.LastClip);
                    still = ReadFrame(CaptureWidth, CaptureHeight);
                }
            }

            frame++;
        }

        static float CheckClip(AudioClip clip)
        {
            if (clip == null || clip.frequency != 24000 || clip.channels != 1 || clip.samples == 0)
                throw new InvalidDataException("The real Chotu clip was not attached.");
            var pcm = new float[clip.samples];
            if (!clip.GetData(pcm, 0)) throw new IOException("Could not read the real synthesized clip.");
            var peak = 0f;
            foreach (var sample in pcm) peak = Mathf.Max(peak, Mathf.Abs(sample));
            if (peak < 0.05f) throw new InvalidDataException("The synthesized clip has insufficient signal.");
            return clip.length;
        }

        Color32[] ReadFrame(int width, int height)
        {
            var active = RenderTexture.active;
            var scaled = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                var inverted = SystemInfo.graphicsUVStartsAtTop;
                Graphics.Blit(game, scaled, new Vector2(1f, inverted ? -1f : 1f), new Vector2(0f, inverted ? 1f : 0f));
                RenderTexture.active = scaled;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                return image.GetPixels32();
            }
            finally
            {
                RenderTexture.active = active;
                Object.DestroyImmediate(image);
                RenderTexture.ReleaseTemporary(scaled);
            }
        }

        void Finish()
        {
            if (readyFrames < 2 || speakingFrames < 2 || still == null || maxChanged < 60)
                throw new InvalidDataException("The capture did not show a changing panel with real speech. Ready frames: " + readyFrames +
                    ", speaking frames: " + speakingFrames + ", changed pixels: " + maxChanged);
            sheet.Apply(false);
            File.WriteAllBytes(Path.Combine(directory, "needle-speak.jpg"), sheet.EncodeToJPG(88));
            var image = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);
            try
            {
                image.SetPixels32(still);
                image.Apply(false);
                File.WriteAllBytes(Path.Combine(directory, "needle-speak.png"), image.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(image);
            }
            var report = new Receipt
            {
                status = "complete",
                frameCount = FrameCount,
                columns = Columns,
                rows = Rows,
                frameWidth = FrameWidth,
                frameHeight = FrameHeight,
                seconds = Seconds,
                readyFrames = readyFrames,
                speakingFrames = speakingFrames,
                clipSeconds = clipSeconds,
                maxChangedPixels = maxChanged,
                maxFrameDelaySeconds = maxDelay,
                warmupFrames = warmupFrames,
                elapsedCaptureSeconds = EditorApplication.timeSinceStartup - start,
                scene = SceneManager.GetActiveScene().path,
                graphicsDevice = SystemInfo.graphicsDeviceType.ToString(),
                sheet = "needle-speak.jpg",
                still = "needle-speak.png",
            };
            File.WriteAllText(Path.Combine(directory, "manifest.json"), JsonUtility.ToJson(report, true) + "\n");
            Debug.Log("NEEDLE_SPEAK_CAPTURE Saved 40 frames and the speaking still from a " + clipSeconds + " s Chotu clip.");
            SessionState.EraseString(RunKey);
            SessionState.EraseFloat(DeadlineKey);
            Dispose();
            EditorApplication.Exit(0);
        }

        void Dispose()
        {
            EditorApplication.update -= Tick;
            if (game != null) Object.DestroyImmediate(game);
            if (sheet != null) Object.DestroyImmediate(sheet);
        }
    }

    [Serializable]
    sealed class Receipt
    {
        public string status;
        public int frameCount;
        public int columns;
        public int rows;
        public int frameWidth;
        public int frameHeight;
        public double seconds;
        public int readyFrames;
        public int speakingFrames;
        public float clipSeconds;
        public int maxChangedPixels;
        public double maxFrameDelaySeconds;
        public int warmupFrames;
        public double elapsedCaptureSeconds;
        public string scene;
        public string graphicsDevice;
        public string sheet;
        public string still;
    }
}
