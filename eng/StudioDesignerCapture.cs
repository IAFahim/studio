using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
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
        public string status = "pending";
        public string detail = "";

        public Shot(string name, string source, string subject)
        {
            this.name = name;
            this.source = source;
            this.subject = subject;
        }

        public bool GameView => source.EndsWith(".unity", StringComparison.Ordinal);
    }

    [Serializable]
    sealed class Manifest
    {
        public string status = "running";
        public string editorVersion = Application.unityVersion;
        public Shot[] captures =
        {
            new Shot("walk-program", "Assets/Motion Matching Demo/Walk Program.asset", "Walk Program Inspector"),
            new Shot("motion-scale", "Tl Unity Playback/Breathe.playable", "Scale"),
            new Shot("ui-progress", "Tl Unity UI/Basics.playable", "Progress fills"),
            new Shot("showcase", "Assets/Showcase/Studio Showcase.unity", "Studio Showcase in Play"),
            new Shot("bond-rules", "Assets/BondSvPlayground/BondSvPlayground.unity", "Sv Lego Playground in Play"),
            new Shot("py-bodies", "Assets/PyDemo/Py Demo.unity", "Py Demo in Play"),
            new Shot("humanoid-clip-switcher", "SA Timeline Clips/Clip Switcher.unity", "Clip Switcher in Play"),
        };
    }

    readonly Manifest manifest = new Manifest();
    readonly string output;
    int index;
    string path;
    Object selection;
    TimelineAsset timeline;
    TimelineEditorWindow timelineWindow;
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
            Application.isBatchMode || !EditorSettings.enterPlayModeOptionsEnabled ||
            (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
        {
            Debug.LogError("Run eng/capture-designer.py with Studio's default Enter Play Mode settings.");
            EditorApplication.Exit(1);
            return;
        }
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
            if (timelineWindow != null)
                timelineWindow.Close();
            EditorSceneManager.OpenScene(path);
            gameWindow = Window("UnityEditor.GameView");
            gameWindow.Focus();
            gameWindow.maximized = true;
            EditorApplication.EnterPlaymode();
            return;
        }

        selection = AssetDatabase.LoadMainAssetAtPath(path);
        if (selection == null)
            throw new InvalidOperationException("Failed to load " + path);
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
        Selection.activeObject = selection;
        var inspector = Window("UnityEditor.InspectorWindow");
        if (!inspector.docked)
            inspector.position = new Rect(1190, 100, 650, 900);
        inspector.Focus();
        inspector.Repaint();
    }

    bool Ready(Shot shot)
    {
        var now = EditorApplication.timeSinceStartup;
        if (!shot.GameView)
            return now - prepareTime >= 1 && Selection.activeObject == selection &&
                (timeline == null || TimelineEditor.inspectedAsset == timeline);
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
            throw new InvalidOperationException("Expected one built asset at " + source + ". Run ./s d in the source checkout.");
        return matches[0];
    }

    static EditorWindow Window(string name)
    {
        var type = TypeCache.GetTypesDerivedFrom<EditorWindow>().Single(window => window.FullName == name);
        return EditorWindow.GetWindow(type);
    }

    static void SaveImage(string path)
    {
        var info = new ProcessStartInfo("import") { UseShellExecute = false };
        info.ArgumentList.Add("-window");
        info.ArgumentList.Add("root");
        info.ArgumentList.Add(path);
        using var grab = Process.Start(info) ?? throw new InvalidOperationException("ImageMagick did not start.");
        if (!grab.WaitForExit(10000))
        {
            grab.Kill();
            throw new TimeoutException("ImageMagick did not finish the Xvfb capture.");
        }
        if (grab.ExitCode != 0 || !File.Exists(path))
            throw new IOException("ImageMagick failed to write " + path);
    }

    void WriteManifest() => File.WriteAllText(Path.Combine(output, "manifest.json"), JsonUtility.ToJson(manifest, true));
}
