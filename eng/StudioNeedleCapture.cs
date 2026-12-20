using System;
using System.IO;
using System.Linq;
using Needle.Samples.Playground;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public sealed class StudioNeedleCapture
{
    [Serializable]
    sealed class Shot
    {
        public string name;
        public string status = "pending";
        public string detail = "";
        public Vector3 squad;
        public float speed;

        public Shot(string name) => this.name = name;
    }

    [Serializable]
    sealed class Report
    {
        public string target = "needle-order";
        public string status = "running";
        public string editorVersion = Application.unityVersion;
        public string graphicsDevice = SystemInfo.graphicsDeviceType.ToString();
        public string renderer = SystemInfo.graphicsDeviceName;
        public string order = "move to 10, 8";
        public Shot[] captures = { new Shot("needle-hold"), new Shot("needle-move") };
    }

    readonly Report report = new Report();
    readonly Vector3 goal = new Vector3(10, 0, 8);
    readonly string output;
    readonly double deadline = EditorApplication.timeSinceStartup + 120;
    NeedlePlaygroundController controller;
    Vector3 start;
    float speed;
    float accepted = -1;
    bool submitted;
    string sceneError;

    StudioNeedleCapture(string output) => this.output = output;

    public static void Run() => EditorApplication.delayCall += StartAfterSearch;

    static void StartAfterSearch() => EditorApplication.update += OpenWhenReady;

    static void OpenWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        EditorApplication.update -= OpenWhenReady;
        try
        {
            var output = Environment.GetEnvironmentVariable("STUDIO_CAPTURE_OUTPUT");
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
                string.IsNullOrEmpty(output) || !Directory.Exists(output) || File.Exists(Path.Combine(output, "manifest.json")))
                throw new InvalidOperationException("Use a graphics batch Editor and a fresh capture directory.");
            if (!EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
                throw new InvalidOperationException("Use the NeedleDemo Enter Play Mode settings.");
            var path = AssetDatabase.FindAssets("NeedlePlayground t:Scene", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Single(p => Path.GetFileName(p) == "NeedlePlayground.unity");
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var rig = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<NeedlePlaygroundController>()).Single();
            rig.AutoDemo = false;
            new StudioNeedleCapture(output).Begin();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    void Begin()
    {
        WriteReport();
        Application.logMessageReceived += RecordError;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    void RecordError(string message, string _, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            sceneError ??= message;
    }

    void Tick()
    {
        try
        {
            if (sceneError != null)
                throw new InvalidOperationException(sceneError);
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Waiting for the Needle engine to accept the order and move the squad.");
            if (!EditorApplication.isPlaying || Time.timeSinceLevelLoad < 0.5f)
                return;
            if (controller == null)
            {
                controller = GameObject.Find("NeedleDemoRig").GetComponent<NeedlePlaygroundController>();
                speed = controller.MoveSpeed;
                start = controller.SquadRoot.position;
                if (controller.AutoDemo || !Mathf.Approximately(speed, 7.5f) || Vector3.Distance(start, goal) < 1)
                    throw new InvalidOperationException("The default squad or speed has changed.");
                controller.MoveSpeed = 0;
            }
            if (!submitted)
            {
                submitted = controller.RunOrder(report.order);
                return;
            }
            var position = controller.SquadRoot.position;
            if (report.captures[0].status == "pending")
            {
                if (Vector3.Distance(start, position) > 0.001f)
                    throw new InvalidOperationException("Squad moved with zero speed.");
                if (!controller.WaypointMarker.gameObject.activeInHierarchy ||
                    Vector3.Distance(controller.WaypointMarker.position, goal) > 0.001f)
                    return;
                if (accepted < 0)
                    accepted = Time.timeSinceLevelLoad;
                if (Time.timeSinceLevelLoad - accepted < 0.5f)
                    return;
                Capture(report.captures[0]);
                controller.MoveSpeed = speed;
                return;
            }
            if (Vector3.Distance(position, goal) > 0.01f)
                return;
            Capture(report.captures[1]);
            report.status = "complete";
        }
        catch (Exception error)
        {
            report.status = "failed";
            var shot = report.captures.FirstOrDefault(value => value.status == "pending");
            if (shot != null)
            {
                shot.status = "failed";
                shot.detail = error.Message;
            }
            Debug.LogException(error);
        }
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= RecordError;
        try { WriteReport(); }
        finally { EditorApplication.Exit(report.status == "complete" ? 0 : 1); }
    }

    void Capture(Shot shot)
    {
        var camera = controller.DemoCamera;
        var original = camera.targetTexture;
        var active = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply(false);
            if (image.GetPixels32().Distinct().Take(16).Count() < 16)
                throw new InvalidOperationException("The Needle arena camera returned a nearly uniform image.");
            using (var file = File.Open(Path.Combine(output, shot.name + ".png"), FileMode.CreateNew))
                file.Write(image.EncodeToPNG());
            shot.squad = controller.SquadRoot.position;
            shot.speed = controller.MoveSpeed;
            shot.status = "captured";
            WriteReport();
        }
        finally
        {
            RenderTexture.active = active;
            camera.targetTexture = original;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
        }
    }

    void WriteReport() => File.WriteAllText(Path.Combine(output, "manifest.json"), JsonUtility.ToJson(report, true));
}
