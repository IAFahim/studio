using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    public sealed class StudioDemoAudit
    {
        const string SessionKey = "Studio.DemoAudit";
        const double LoadLimit = 150;
        const double ExitLimit = 30;
        const double ObserveSeconds = 20;
        const int Width = 960;
        const int Height = 540;

        enum Phase { Next, Loading, Playing, Leaving }

        [Serializable]
        sealed class Card
        {
            public string Library;
            public string Title;
            public string Description;
            public string Package;
            public string Folder;
            public string Status;
            public string[] Scenes;
            public bool CanReadInstructions;
        }

        [Serializable]
        sealed class Receipt
        {
            public string Library;
            public string Title;
            public string Scene;
            public string Folder;
            public string Status;
            public string Problem;
            public int Errors;
            public int FramesAdvanced;
            public double PlayedSeconds;
            public List<string> Screenshots = new List<string>();
        }

        [Serializable]
        sealed class Audit
        {
            public string Output;
            public string Unity;
            public string Graphics;
            public List<Card> Cards = new List<Card>();
            public List<Receipt> Scenes = new List<Receipt>();
            public Phase Phase;
            public int Index;
            public double Deadline;
            public double Started;
            public int StartFrame;
            public int NextShot;
        }

        readonly Audit audit;
        readonly List<(LogType Type, string Message, string Trace)> errors = new List<(LogType, string, string)>();
        readonly Action<string, bool> openScene = EditorMethod<Action<string, bool>>(typeof(StudioWindow), "OpenScene");
        readonly Func<bool> subScenesLoaded = EditorMethod<Func<bool>>(typeof(StudioPreviewRecorder), "SubScenesLoaded");
        bool captureErrors;
        volatile bool damaged;
        volatile bool healed;

        StudioDemoAudit(Audit audit)
        {
            this.audit = audit;
        }

        public static void Run()
        {
            if (!Application.isBatchMode)
            {
                Debug.LogError("STUDIO_AUDIT Run from a batch Editor without -quit.");
                return;
            }
            try
            {
                if (InPlayTransition)
                    throw new InvalidOperationException("Run the audit from an idle batch Editor without -quit.");
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Use a real graphics device for the demo audit.");
                var logs = Environment.GetEnvironmentVariable("STUDIO_LOG_DIR");
                if (string.IsNullOrWhiteSpace(logs))
                    throw new InvalidOperationException("Set STUDIO_LOG_DIR to a writable native path.");
                var settings = AssetDatabase.LoadAssetAtPath<StudioSettings>(StudioSettings.AssetPath);
                if (settings == null)
                    throw new InvalidOperationException("Run ./s d before auditing the demos.");

                var output = Path.Combine(Path.GetFullPath(logs), "audit");
                Directory.CreateDirectory(output);
                if (Directory.EnumerateFileSystemEntries(output).Any())
                    throw new InvalidOperationException("Use an empty audit directory for this run.");
                var audit = Catalog(output, settings);
                File.WriteAllText(Path.Combine(output, "catalog.json"), JsonUtility.ToJson(audit, true));
                audit.Scenes = new[] { "Hello sv", "Arena", "Menu", "Hello sv" }
                    .Select((name, index) => { var original = audit.Scenes.First(scene => scene.Title == name); return new Receipt { Library = original.Library, Title = name, Scene = original.Scene, Folder = "Check" + index, Status = "queued" }; }).ToList();
                var runner = new StudioDemoAudit(audit);
                runner.Save();
                EditorApplication.delayCall += runner.Attach;
            }
            catch (Exception error)
            {
                Debug.LogError("STUDIO_AUDIT " + error);
                EditorApplication.Exit(2);
            }
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (!Application.isBatchMode || AssetDatabase.IsAssetImportWorkerProcess()) return;
            var json = SessionState.GetString(SessionKey, "");
            if (json.Length == 0) return;
            try
            {
                new StudioDemoAudit(JsonUtility.FromJson<Audit>(json)).Attach();
            }
            catch (Exception error)
            {
                SessionState.EraseString(SessionKey);
                Debug.LogError("STUDIO_AUDIT Could not resume after reload. " + error);
                EditorApplication.Exit(2);
            }
        }

        static T EditorMethod<T>(Type type, string name) where T : Delegate
        {
            var method = type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            return (T)method.CreateDelegate(typeof(T));
        }

        static Audit Catalog(string output, StudioSettings settings)
        {
            var audit = new Audit { Output = output, Unity = Application.unityVersion, Graphics = SystemInfo.graphicsDeviceType.ToString() };
            AddCard(audit, new Card
            {
                Library = "Showcase",
                Title = "Studio Showcase",
                Status = StudioShowcaseBuilder.IsBuilt ? "playable" : "not built",
                Scenes = StudioShowcaseBuilder.IsBuilt ? new[] { StudioShowcaseBuilder.ScenePath } : Array.Empty<string>()
            });
            var demos = StudioDemos.All(settings);
            foreach (var library in demos.GroupBy(demo => demo.Library))
                foreach (var demo in library)
                    AddCard(audit, new Card
                    {
                        Library = demo.Library,
                        Title = demo.Title,
                        Description = demo.Description,
                        Package = demo.Package,
                        Folder = demo.Folder,
                        Status = !demo.Imported ? "not imported" : demo.Scenes.Count != 0 ? "playable" :
                            demo.HasBuilder ? "no scene built" : "no playable scene",
                        Scenes = demo.Scenes.ToArray(),
                        CanReadInstructions = demo.Imported && demo.Readme != null
                    });
            AddCard(audit, new Card
            {
                Library = "Needle",
                Title = "Needle",
                Folder = "libs/needle-cs/unity/NeedleDemo",
                Status = "separate Unity project",
                Scenes = Array.Empty<string>()
            });
            return audit;
        }

        static void AddCard(Audit audit, Card card)
        {
            audit.Cards.Add(card);
            foreach (var scene in card.Scenes)
            {
                var number = (audit.Scenes.Count + 1).ToString("D3", CultureInfo.InvariantCulture);
                audit.Scenes.Add(new Receipt
                {
                    Library = card.Library,
                    Title = card.Title,
                    Scene = scene,
                    Folder = number + "-" + FileName(card.Library + "-" + Path.GetFileNameWithoutExtension(scene)),
                    Status = "queued"
                });
            }
        }

        static string FileName(string value)
        {
            var file = new StringBuilder();
            foreach (var ch in value)
            {
                if (file.Length == 64) break;
                file.Append((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') ? ch : '-');
            }
            return file.ToString().Trim('-');
        }

        Receipt Current => audit.Index < audit.Scenes.Count ? audit.Scenes[audit.Index] : null;
        double Now => EditorApplication.timeSinceStartup;
        static bool InPlayTransition => EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode;

        void Attach()
        {
            captureErrors = audit.Phase != Phase.Next;
            AssemblyReloadEvents.beforeAssemblyReload += Detach;
            Application.logMessageReceivedThreaded += RecordError;
            EditorApplication.update += Tick;
        }

        void Detach()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= Detach;
            Application.logMessageReceivedThreaded -= RecordError;
            EditorApplication.update -= Tick;
            DrainErrors(true);
        }

        void Save() => SessionState.SetString(SessionKey, JsonUtility.ToJson(audit));

        void RecordError(string message, string trace, LogType type)
        {
            if (type == LogType.Log)
            {
                if (message.Contains("hero health 25, knight health 85 shield 0, hero low health True")) damaged = true;
                if (message.Contains("hero health 75, knight health 85 shield 0, hero low health False") && damaged) healed = true;
            }
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            lock (errors)
                if (captureErrors && errors.Count < 100) errors.Add((type, message, trace));
        }

        void DrainErrors(bool stop = false)
        {
            lock (errors)
            {
                if (stop) captureErrors = false;
                if (errors.Count == 0) return;
                var receipt = Current;
                receipt.Errors += errors.Count;
                try
                {
                    using var file = File.AppendText(Path.Combine(audit.Output, receipt.Folder, "console-errors.log"));
                    foreach (var error in errors)
                        file.WriteLine(error.Type + " " + error.Message + "\n" + error.Trace + "\n");
                }
                catch (Exception error)
                {
                    receipt.Problem = "Could not write the Console log. " + error.Message;
                }
                errors.Clear();
            }
            Save();
        }

        void Tick()
        {
            try
            {
                DrainErrors();
                if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                if (Current != null && Current.Errors >= 10 && (audit.Phase == Phase.Playing || audit.Phase == Phase.Loading)) { Leave("Repeated Console errors"); return; }
                switch (audit.Phase)
                {
                    case Phase.Next:
                        if (InPlayTransition) return;
                        if (Current == null) Finish();
                        else Open();
                        break;
                    case Phase.Loading:
                        WaitForScene();
                        break;
                    case Phase.Playing:
                        Observe();
                        break;
                    case Phase.Leaving:
                        if (!InPlayTransition) Complete();
                        else if (Now >= audit.Deadline) throw new TimeoutException("The Editor did not leave Play mode.");
                        break;
                }
            }
            catch (Exception error)
            {
                if (Current != null && audit.Phase != Phase.Leaving)
                    Leave(error.GetBaseException().Message);
                else
                {
                    if (Current != null)
                    {
                        Current.Problem = error.GetBaseException().Message;
                        Current.Status = "failed";
                    }
                    Finish(2);
                }
            }
        }

        void Open()
        {
            var receipt = Current;
            var folder = Path.Combine(audit.Output, receipt.Folder);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "console-errors.log"), "");
            receipt.Status = "loading";
            audit.Phase = Phase.Loading;
            audit.Deadline = Now + LoadLimit;
            audit.Started = 0;
            audit.NextShot = 0;
            Save();
            damaged = healed = false;
            lock (errors) captureErrors = true;

            for (var i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("The Editor has unsaved scenes. The audit did not open a save dialog.");
            if (receipt.Scene == StudioShowcaseBuilder.ScenePath)
            {
                if (!StudioShowcaseBuilder.IsBuilt) throw new FileNotFoundException(receipt.Scene);
                StudioShowcaseBuilder.Open(true);
            }
            else openScene(receipt.Scene, true);

            if (!InPlayTransition)
                throw new InvalidOperationException("The Studio Play command did not enter Play mode.");
        }

        void WaitForScene()
        {
            if (Now >= audit.Deadline)
                throw new TimeoutException("The scene camera or its auto-loaded SubScenes did not become ready.");
            if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != Current.Scene ||
                FindCamera() == null || !subScenesLoaded()) return;
            audit.Started = Now;
            audit.StartFrame = Time.frameCount;
            Current.Status = "playing";
            audit.Phase = Phase.Playing;
            Save();
        }

        void Observe()
        {
            var receipt = Current;
            receipt.PlayedSeconds = Now - audit.Started;
            receipt.FramesAdvanced = Time.frameCount - audit.StartFrame;
            if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != receipt.Scene)
            {
                Leave("The demo left its scene or stopped Play mode during the observation.");
                return;
            }

            var seconds = audit.NextShot == 0 ? 3 : audit.NextShot == 1 ? 10 : 19;
            if (audit.NextShot < 3 && receipt.PlayedSeconds >= seconds)
            {
                audit.NextShot++;
                try
                {
                    var name = seconds.ToString("D2", CultureInfo.InvariantCulture) + "s.png";
                    Screenshot(Path.Combine(audit.Output, receipt.Folder, name));
                    receipt.Screenshots.Add(name);
                }
                catch (Exception error)
                {
                    var problem = "Screenshot at " + seconds + "s failed. " + error.GetBaseException().Message;
                    receipt.Problem = string.IsNullOrEmpty(receipt.Problem) ? problem : receipt.Problem + "\n" + problem;
                }
                Save();
            }

            if (receipt.PlayedSeconds >= ObserveSeconds && audit.NextShot == 3)
                Leave(receipt.FramesAdvanced <= 0 ? "No Play mode frames advanced." : null);
        }

        static Camera FindCamera() => Camera.main != null ? Camera.main :
            Camera.allCameras.FirstOrDefault(camera => camera.enabled && camera.targetDisplay == 0);

        void Screenshot(string path)
        {
            var camera = FindCamera();
            if (camera == null) throw new InvalidOperationException("The scene has no active camera for display 0.");
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            Texture2D texture = null;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                var png = texture.EncodeToPNG();
                if (png == null || png.Length <= 8) throw new IOException("The camera did not yield a PNG.");
                File.WriteAllBytes(path, png);
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                if (texture != null) Object.DestroyImmediate(texture);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        void Leave(string problem)
        {
            if (!string.IsNullOrEmpty(problem))
                Current.Problem = string.IsNullOrEmpty(Current.Problem) ? problem : Current.Problem + "\n" + problem;
            audit.Phase = Phase.Leaving;
            audit.Deadline = Now + ExitLimit;
            Save();
            if (InPlayTransition) EditorApplication.ExitPlaymode();
        }

        void Complete()
        {
            DrainErrors(true);
            var receipt = Current;
            if (receipt.Title == "Hello sv" && (!damaged || !healed))
                receipt.Problem = "Hello sv never reported both live snapshots " + receipt.Problem;
            receipt.Status = receipt.Errors == 0 && string.IsNullOrEmpty(receipt.Problem) && receipt.Screenshots.Count == 3
                ? "passed" : "failed";
            File.WriteAllText(Path.Combine(audit.Output, receipt.Folder, "result.json"), JsonUtility.ToJson(receipt, true));
            Debug.Log("STUDIO_AUDIT " + receipt.Status + " " + receipt.Scene + " with " + receipt.Errors + " Console errors.");
            audit.Index++;
            audit.Phase = Phase.Next;
            Save();
        }

        void Finish(int code = 0)
        {
            Detach();
            SessionState.EraseString(SessionKey);
            var passed = audit.Scenes.Count(scene => scene.Status == "passed");
            try
            {
                File.WriteAllText(Path.Combine(audit.Output, "results.json"), JsonUtility.ToJson(audit, true));
            }
            catch (Exception error)
            {
                Debug.LogError("STUDIO_AUDIT Could not write results. " + error.Message);
                code = 2;
            }
            Debug.Log("STUDIO_AUDIT " + passed + "/" + audit.Scenes.Count + " scenes passed. Artifacts: " + audit.Output);
            EditorApplication.Exit(code != 0 ? code : passed != 0 && passed == audit.Scenes.Count ? 0 : 1);
        }
    }
}
