using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
#if STUDIO_CAPTURE_TIMELINE
using UnityEditor.Timeline;
using UnityEngine.Timeline;
#endif
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public sealed class StudioDesignerCapture
{
    [Serializable]
    sealed class Shot
    {
        public string name;
        public string source;
        public string subject;
        public string inspectorObject = "";
        public string inspectorComponent = "";
        public string status = "pending";
        public string detail = "";

        public Shot(string name, string source, string subject)
        {
            this.name = name;
            this.source = source;
            this.subject = subject;
        }

        public bool GameView => string.IsNullOrEmpty(inspectorObject) && source.EndsWith(".unity", StringComparison.Ordinal);
    }

    [Serializable]
    sealed class Manifest
    {
        public string status = "running";
        public string editorVersion = Application.unityVersion;
#if STUDIO_CAPTURE_TIMELINE
        public string target = "studio";
#else
        public string target = "needle";
#endif
        public Shot[] captures =
        {
#if STUDIO_CAPTURE_TIMELINE
            new Shot("walk-program", "Assets/Motion Matching Demo/Walk Program.asset", "Walk Program Inspector"),
            new Shot("motion-scale", "Tl Unity Playback/Breathe.playable", "Scale"),
            new Shot("ui-progress", "Tl Unity UI/Basics.playable", "Progress fills"),
            new Shot("gi-profile", "Gi Entities/CrowdProfile.asset", "Gi Crowd Profile Inspector"),
            new Shot("showcase", "Assets/Showcase/Studio Showcase.unity", "Studio Showcase in Play"),
            new Shot("bond-rules", "Assets/BondSvPlayground/BondSvPlayground.unity", "Sv Lego Playground in Play"),
            new Shot("py-bodies", "Assets/PyDemo/Py Demo.unity", "Py Demo in Play"),
            new Shot("humanoid-clip-switcher", "SA Timeline Clips/Clip Switcher.unity", "Clip Switcher in Play"),
#else
            new Shot("needle-controller", "Needle Inference/NeedlePlayground.unity", "Needle Playground Controller Inspector")
            {
                inspectorObject = "NeedleDemoRig",
                inspectorComponent = "Needle.Samples.Playground.NeedlePlaygroundController"
            },
#endif
        };
    }

    readonly Manifest manifest = new Manifest();
    readonly string output;
    int index;
    string path;
    Object selection;
#if STUDIO_CAPTURE_TIMELINE
    TimelineAsset timeline;
    TimelineEditorWindow timelineWindow;
#endif
    EditorWindow gameWindow;
    double prepareTime;
    double gameTime;
    bool prepared;
    string sceneError;

    StudioDesignerCapture(string output) => this.output = output;

    public static void Run()
    {
        var output = Environment.GetEnvironmentVariable("STUDIO_CAPTURE_OUTPUT");
        if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) ||
            Application.isBatchMode)
        {
            Debug.LogError("Run eng/capture-designer.py on the dedicated Xvfb display.");
            EditorApplication.Exit(1);
            return;
        }
#if STUDIO_CAPTURE_TIMELINE
        if (!EditorSettings.enterPlayModeOptionsEnabled ||
            (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
        {
            Debug.LogError("Run eng/capture-designer.py with Studio's default Enter Play Mode settings.");
            EditorApplication.Exit(1);
            return;
        }
#endif
        new StudioDesignerCapture(output).Start();
    }

    void Start()
    {
        WriteManifest();
        EditorApplication.update += Tick;
        Application.logMessageReceived += NoteSceneError;
    }

    void NoteSceneError(string message, string _, LogType type)
    {
        if (prepared && EditorApplication.isPlaying && (type == LogType.Error || type == LogType.Exception))
            sceneError ??= message;
    }

    void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        if (!prepared && (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode))
            return;
        if (index == manifest.captures.Length)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= NoteSceneError;
            var complete = manifest.captures.All(shot => shot.status == "captured");
            manifest.status = complete ? "complete" : "failed";
            WriteManifest();
            EditorApplication.Exit(complete ? 0 : 1);
            return;
        }
        var shot = manifest.captures[index];
        try
        {
            if (!prepared)
            {
                prepareTime = EditorApplication.timeSinceStartup;
                gameTime = 0;
                sceneError = null;
                prepared = true;
                shot.status = "preparing";
                WriteManifest();
                Prepare(shot);
                return;
            }
            if (sceneError != null)
                throw new InvalidOperationException(sceneError);
            if (EditorApplication.timeSinceStartup - prepareTime > 60)
                throw new TimeoutException("The selected view did not become ready.");
            if (!Ready(shot))
                return;
            SaveImage(Path.Combine(output, shot.name + ".png"));
            shot.status = "captured";
        }
        catch (Exception error)
        {
            shot.status = "failed";
            shot.detail = error.Message;
            Debug.LogException(error);
        }
        if (shot.GameView && EditorApplication.isPlaying)
            EditorApplication.ExitPlaymode();
        prepared = false;
        index++;
        WriteManifest();
    }

    void Prepare(Shot shot)
    {
        path = ResolvePath(shot.source);
        shot.source = path;
        if (shot.GameView)
        {
#if STUDIO_CAPTURE_TIMELINE
            if (timelineWindow != null)
                timelineWindow.Close();
#endif
            EditorSceneManager.OpenScene(path);
            gameWindow = Window("UnityEditor.GameView");
            gameWindow.Focus();
            gameWindow.maximized = true;
            EditorApplication.EnterPlaymode();
            return;
        }

        selection = string.IsNullOrEmpty(shot.inspectorObject)
            ? AssetDatabase.LoadMainAssetAtPath(path)
            : OpenInspectorObject(path, shot);
        if (selection == null)
            throw new InvalidOperationException("Failed to load " + path);
#if STUDIO_CAPTURE_TIMELINE
        timeline = selection as TimelineAsset;
        if (timeline != null)
        {
            var clip = timeline.GetOutputTracks()
                .SelectMany(track => track.GetClips())
                .Single(candidate => candidate.displayName == shot.subject || candidate.GetParentTrack().name == shot.subject);
            timelineWindow = TimelineEditor.GetOrCreateWindow();
            timelineWindow.locked = true;
            timelineWindow.SetTimeline(timeline);
            if (!timelineWindow.docked)
                timelineWindow.position = new Rect(30, 600, 1100, 430);
            selection = clip.asset;
        }
        else if (timelineWindow != null)
            timelineWindow.Close();
#endif
        Selection.activeObject = selection;
        var inspector = Window("UnityEditor.InspectorWindow");
        if (!inspector.docked)
            inspector.position = new Rect(1190, 100, 650, 900);
        inspector.Focus();
        inspector.Repaint();
    }

    static GameObject OpenInspectorObject(string scenePath, Shot shot)
    {
        var scene = EditorSceneManager.OpenScene(scenePath);
        var target = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Select(transform => transform.gameObject)
            .SingleOrDefault(item => item.name == shot.inspectorObject);
        if (target == null || !target.GetComponents<MonoBehaviour>()
            .Any(component => component != null && component.GetType().FullName == shot.inspectorComponent))
            throw new InvalidOperationException($"Expected {shot.inspectorObject} with {shot.inspectorComponent} in {scenePath}.");
        return target;
    }

    bool Ready(Shot shot)
    {
        var now = EditorApplication.timeSinceStartup;
        if (!shot.GameView)
        {
#if STUDIO_CAPTURE_TIMELINE
            if (timeline != null && TimelineEditor.inspectedAsset != timeline)
                return false;
#endif
            return now - prepareTime >= 1 && Selection.activeObject == selection;
        }
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != path ||
            Camera.allCamerasCount == 0 || Time.timeSinceLevelLoad < 1.5f)
            return false;
        if (gameTime == 0)
        {
            gameTime = now;
            gameWindow.Focus();
            gameWindow.Repaint();
        }
        return now - gameTime >= 0.5;
    }

    static string ResolvePath(string source)
    {
        if (File.Exists(source))
            return source;
        var separator = source.IndexOf('/');
        var search = Path.Combine("Assets/Samples", source.Substring(0, separator));
        var matches = Directory.Exists(search)
            ? Directory.GetFiles(search, source.Substring(separator + 1), SearchOption.AllDirectories)
            : Array.Empty<string>();
        if (matches.Length != 1)
            throw new InvalidOperationException("Expected one imported sample asset at " + source +
                ". Check that the source project has the sample and remove duplicate imported versions.");
        return matches[0];
    }

    static EditorWindow Window(string name)
    {
        var type = TypeCache.GetTypesDerivedFrom<EditorWindow>().Single(window => window.FullName == name);
        return EditorWindow.GetWindow(type);
    }

    static void SaveImage(string path)
    {
        var displayName = Environment.GetEnvironmentVariable("DISPLAY");
        var authority = Environment.GetEnvironmentVariable("STUDIO_CAPTURE_XAUTHORITY");
        if (string.IsNullOrEmpty(displayName) || displayName[0] != ':' ||
            !int.TryParse(displayName.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
            string.IsNullOrEmpty(authority) || authority != Environment.GetEnvironmentVariable("XAUTHORITY") ||
            !File.Exists(authority))
            throw new InvalidOperationException("Capture requires the launcher-owned Xvfb display and authorization file.");
        var size = Environment.GetEnvironmentVariable("STUDIO_CAPTURE_SIZE")?.Split('x');
        if (size == null || size.Length != 2 ||
            !int.TryParse(size[0], out var width) || width <= 0 ||
            !int.TryParse(size[1], out var height) || height <= 0)
            throw new InvalidOperationException("The launcher did not supply a capture size.");
        var display = X11.XOpenDisplay(displayName);
        if (display == IntPtr.Zero)
            throw new InvalidOperationException($"Cannot open the dedicated Xvfb display {displayName}. Check launcher.log and Xauthority.");
        Color32[] pixels;
        try
        {
            var screen = X11.XDefaultScreen(display);
            var displayWidth = X11.XDisplayWidth(display, screen);
            var displayHeight = X11.XDisplayHeight(display, screen);
            if (displayWidth != width || displayHeight != height)
                throw new InvalidOperationException($"Xvfb is {displayWidth}x{displayHeight}, expected {width}x{height}.");
            var image = X11.XGetImage(display, X11.XRootWindow(display, screen), 0, 0,
                (uint)width, (uint)height, (UIntPtr)0x00ffffff, 2);
            if (image == IntPtr.Zero)
                throw new IOException($"XGetImage could not read the root window on Xvfb display {displayName}.");
            try
            {
                pixels = ReadPixels(Marshal.PtrToStructure<X11.Image>(image), width, height);
            }
            finally
            {
                X11.XDestroyImage(image);
            }
        }
        finally
        {
            X11.XCloseDisplay(display);
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels32(pixels);
            var png = texture.EncodeToPNG();
            if (png == null || png.Length == 0)
                throw new IOException("Unity could not encode the captured Xvfb pixels as PNG.");
            File.WriteAllBytes(path, png);
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    static Color32[] ReadPixels(X11.Image image, int width, int height)
    {
        if (image.Width != width || image.Height != height || image.XOffset != 0 || image.Format != 2 ||
            image.Depth != 24 || image.BitsPerPixel != 32 || image.ByteOrder != 0 || image.Data == IntPtr.Zero ||
            image.BytesPerLine < checked(width * 4) || image.RedMask != (UIntPtr)0xff0000 ||
            image.GreenMask != (UIntPtr)0x00ff00 || image.BlueMask != (UIntPtr)0x0000ff)
        {
            throw new InvalidOperationException($"Xvfb returned an unsupported pixel layout (depth {image.Depth}, " +
                $"{image.BitsPerPixel} bits/pixel, byte order {image.ByteOrder}). Use a 24-bit Xvfb screen.");
        }
        var raw = new byte[checked(image.BytesPerLine * height)];
        Marshal.Copy(image.Data, raw, 0, raw.Length);
        var pixels = new Color32[checked(width * height)];
        var colours = new System.Collections.Generic.HashSet<int>();
        for (var y = 0; y < height; y++)
        {
            var source = y * image.BytesPerLine;
            var target = (height - 1 - y) * width;
            for (var x = 0; x < width; x++, source += 4, target++)
            {
                var blue = raw[source];
                var green = raw[source + 1];
                var red = raw[source + 2];
                pixels[target] = new Color32(red, green, blue, 255);
                if (colours.Count < 16)
                    colours.Add(red << 16 | green << 8 | blue);
            }
        }
        if (colours.Count < 16)
            throw new IOException($"Xvfb returned only {colours.Count} colours. Check that the Editor is visible on its virtual display.");
        return pixels;
    }

    static class X11
    {
        const string Library = "libX11.so.6";

        [StructLayout(LayoutKind.Sequential)]
        internal struct Image
        {
            public int Width, Height, XOffset, Format;
            public IntPtr Data;
            public int ByteOrder, BitmapUnit, BitmapBitOrder, BitmapPad, Depth, BytesPerLine, BitsPerPixel;
            public UIntPtr RedMask, GreenMask, BlueMask;
        }

        [DllImport(Library)] internal static extern IntPtr XOpenDisplay(string name);
        [DllImport(Library)] internal static extern int XCloseDisplay(IntPtr display);
        [DllImport(Library)] internal static extern int XDefaultScreen(IntPtr display);
        [DllImport(Library)] internal static extern int XDisplayWidth(IntPtr display, int screen);
        [DllImport(Library)] internal static extern int XDisplayHeight(IntPtr display, int screen);
        [DllImport(Library)] internal static extern UIntPtr XRootWindow(IntPtr display, int screen);
        [DllImport(Library)] internal static extern IntPtr XGetImage(IntPtr display, UIntPtr window, int x, int y,
            uint width, uint height, UIntPtr planeMask, int format);
        [DllImport(Library)] internal static extern int XDestroyImage(IntPtr image);
    }

    void WriteManifest() => File.WriteAllText(Path.Combine(output, "manifest.json"), JsonUtility.ToJson(manifest, true));
}
