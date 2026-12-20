using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Studio.Editor
{
    public sealed class StudioPilotCapture
    {
        const int Width = 620;
        const int Height = 920;
        const double WaitSeconds = 25;
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        [Serializable]
        sealed class Capture
        {
            public string Title;
            public string Status = "pending";
            public string Caption;
            public string Image;
            public string Error;
            public int Frame;
            public int ActiveTextures;
            public int SheetWidth;
            public int SheetHeight;
            public int Width;
            public int Height;
        }

        [Serializable]
        sealed class Report
        {
            public string Mode;
            public string Unity;
            public string Graphics;
            public Capture[] Cards;
        }

        readonly string output;
        readonly Report report;
        readonly bool previousAnimate = StudioPreview.Animate;
        StudioWindow window;
        IPanel panel;
        ScrollView scroll;
        VisualElement card;
        int index;
        int firstFrame = -1;
        bool advanced;
        double deadline;

        StudioPilotCapture(string output, string[] names)
        {
            this.output = output;
            report = new Report
            {
                Mode = Application.isBatchMode ? "batch StudioWindow editor panel" : "StudioWindow floating editor panel",
                Unity = Application.unityVersion,
                Graphics = SystemInfo.graphicsDeviceType.ToString(),
                Cards = names.Select(name => new Capture { Title = name }).ToArray()
            };
        }

        public static void Run()
        {
            StudioPilotCapture probe = null;
            try
            {
                if (!Application.isBatchMode && !IsDedicatedDisplay())
                    throw new InvalidOperationException("Use batch mode or the dedicated Xvfb display for Studio pilot capture.");
                if (EditorApplication.isPlayingOrWillChangePlaymode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Use a graphics-enabled Editor in Edit mode.");
                if (AssetDatabase.LoadAssetAtPath<StudioSettings>(StudioSettings.AssetPath) == null)
                    throw new InvalidOperationException("Run ./s d before opening the Studio pilot cards.");
                var available = new[] { "Studio Showcase", "Hello Tl", "Many At Once", "Control Demo", "Force Demo", "Events demo", "Crowd demo", "Motion demo", "Stats demo", "Inventory demo", "Basics", "Hud", "Inventory", "Cards", "Menu", "Hello sv", "Arena", "Crowd", "Territory", "Stealth", "Read", "Showcase and Crowd", "Reactions Demo", "Clip Switcher", "Playground", "Py Demo", "Bond Influence Playground", "Bond Playground", "Bond Sv Playground", "Bond Timeline Unit", "Motion Matching Demo", "Speak" };
                var selection = Environment.GetEnvironmentVariable("STUDIO_PILOT_CARDS");
                var names = string.IsNullOrWhiteSpace(selection) ? available : selection.Split(',').Select(value =>
                    available.FirstOrDefault(name => string.Equals(name, value.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? throw new ArgumentException("Unknown pilot card " + value.Trim())).Distinct().ToArray();
                var run = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                var output = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "pilot", run);
                Directory.CreateDirectory(output);
                probe = new StudioPilotCapture(output, names);
                probe.Start();
            }
            catch (Exception error)
            {
                probe?.Close();
                Debug.LogError("STUDIO_PILOT " + error.GetBaseException().Message);
                if (Application.isBatchMode || IsDedicatedDisplay()) EditorApplication.Exit(2);
            }
        }

        static bool IsDedicatedDisplay()
        {
            var display = Environment.GetEnvironmentVariable("DISPLAY");
            var authority = Environment.GetEnvironmentVariable("STUDIO_PILOT_XAUTHORITY");
            return Application.platform == RuntimePlatform.LinuxEditor &&
                !string.IsNullOrEmpty(display) && display[0] == ':' &&
                int.TryParse(display.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out _) &&
                !string.IsNullOrEmpty(authority) && authority == Environment.GetEnvironmentVariable("XAUTHORITY") &&
                File.Exists(authority);
        }

        void Start()
        {
            StudioPreview.Animate = true;
            window = ScriptableObject.CreateInstance<StudioWindow>();
            window.titleContent = new GUIContent("Studio pilot");
            window.position = new Rect(30, 40, Width, Height);
            window.minSize = new Vector2(Width, Height);
            if (Application.isBatchMode) panel = CreatePanel(window);
            else window.ShowUtility();
            window.Rebuild();
            deadline = EditorApplication.timeSinceStartup + WaitSeconds;
            Save();
            Debug.Log("STUDIO_PILOT " + report.Mode + ". Artifacts: " + output);
            EditorApplication.update += Tick;
        }

        static IPanel CreatePanel(StudioWindow window)
        {
            var toolkit = typeof(VisualElement).Assembly;
            var panelType = toolkit.GetType("UnityEngine.UIElements.Panel", true);
            var create = Method(panelType, "CreateEditorPanel", Static, typeof(ScriptableObject));
            var panel = (IPanel)create.Invoke(null, new object[] { window });
            var tree = panel.visualTree;
            tree.style.width = Width;
            tree.style.height = Height;
            tree.style.backgroundColor = (Color)(EditorGUIUtility.isProSkin ?
                new Color32(56, 56, 56, 255) : new Color32(194, 194, 194, 255));
            var editorUtility = typeof(EditorWindow).Assembly.GetType("UnityEditor.UIElements.UIElementsEditorUtility", true);
            Method(editorUtility, "AddDefaultEditorStyleSheets", Static, typeof(VisualElement))
                .Invoke(null, new object[] { tree });
            var content = window.rootVisualElement;
            content.style.flexGrow = 1;
            content.style.minHeight = 0;
            content.style.minWidth = 0;
            tree.Add(content);
            return panel;
        }

        static MethodInfo Method(Type type, string name, BindingFlags flags, params Type[] parameters) =>
            type.GetMethod(name, flags, null, parameters, null) ?? throw new MissingMethodException(type.FullName, name);

        void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (index >= report.Cards.Length)
            {
                if (Application.isBatchMode && scroll != null && report.Cards.All(item => item.Status == "captured"))
                {
                    try { if (ScrollFrame()) return; }
                    catch (Exception ex)
                    {
                        Debug.LogError("STUDIO_SCROLL " + ex.GetBaseException().Message);
                        Close();
                        EditorApplication.Exit(2);
                        return;
                    }
                }
                Close();
                EditorApplication.Exit(report.Cards.All(item => item.Status == "captured") ? 0 : 1);
                return;
            }
            var capture = report.Cards[index];
            try
            {
                panel ??= window.rootVisualElement.panel;
                if (panel == null)
                {
                    CheckDeadline("The Studio window has no Editor panel.");
                    return;
                }
                if (Application.isBatchMode)
                {
                    Method(panel.GetType(), "TickSchedulingUpdaters", Instance).Invoke(panel, null);
                    Method(panel.GetType(), "Repaint", Instance).Invoke(panel, null);
                }
                else window.Repaint();

                scroll ??= window.rootVisualElement.Q<ScrollView>();
                if (scroll == null || scroll.contentViewport.worldBound.height <= 1)
                {
                    CheckDeadline("The Studio ScrollView did not lay out.");
                    return;
                }
                if (card == null)
                {
                    card = FindCard(capture.Title);
                    scroll.ScrollTo(card);
                    return;
                }
                var preview = card.Q<StudioPreview>("studio-preview");
                if (preview == null) throw new InvalidOperationException("The pilot card has no StudioPreview.");
                var caption = card.Q<Label>("studio-caption");
                if (caption == null) throw new InvalidOperationException("The pilot card has no caption label.");

                var viewport = scroll.contentViewport.worldBound;
                var bounds = card.worldBound;
                if (!Contains(viewport, bounds))
                {
                    scroll.scrollOffset = new Vector2(scroll.scrollOffset.x, Mathf.Max(0, scroll.scrollOffset.y + bounds.yMin - viewport.yMin - 2));
                    CheckDeadline("The entire card did not scroll into view.");
                    return;
                }
                if (preview.Sheet == null || preview.ShownFrame < 0 || preview.ShownFrame >= StudioPreview.Frames)
                {
                    CheckDeadline("The visible card did not load a preview texture and frame.");
                    return;
                }
                if (preview.Sheet.width != StudioPreview.Columns * StudioPreview.FrameWidth ||
                    preview.Sheet.height != StudioPreview.Rows * StudioPreview.FrameHeight)
                    throw new InvalidOperationException("The preview texture does not match the video sheet dimensions.");
                if (firstFrame < 0) firstFrame = preview.ShownFrame;
                advanced |= preview.ShownFrame != firstFrame;
                int targetFrame = capture.Title switch
                {
                    "Studio Showcase" => 36,
                    "Hello Tl" => 29,
                    "Many At Once" => 27,
                    "Control Demo" => 1,
                    "Force Demo" => 24,
                    "Events demo" => 2,
                    "Crowd demo" => 22,
                    "Motion demo" => 21,
                    "Stats demo" => 2,
                    "Inventory demo" => 32,
                    "Basics" => 18,
                    "Hud" => 1,
                    "Inventory" => 1,
                    "Cards" => 10,
                    "Menu" => 1,
                    "Hello sv" => 1,
                    "Arena" => 36,
                    "Crowd" => 1,
                    "Territory" => 35,
                    "Stealth" => 6,
                    "Read" => 28,
                    "Showcase and Crowd" => 1,
                    "Reactions Demo" => 1,
                    "Clip Switcher" => 2,
                    "Playground" => 1,
                    "Py Demo" => 27,
                    "Bond Influence Playground" => 36,
                    "Bond Playground" => 33,
                    "Bond Sv Playground" => 1,
                    "Bond Timeline Unit" => 1,
                    "Motion Matching Demo" => 36,
                    "Speak" => 1,
                    _ => 14
                };
                if (!advanced || preview.ShownFrame < targetFrame || caption.resolvedStyle.display == DisplayStyle.None || string.IsNullOrWhiteSpace(caption.text) ||
                    !Contains(preview.worldBound, caption.worldBound))
                {
                    CheckDeadline("The preview did not animate with a visible caption.");
                    return;
                }

                var labels = card.Query<Label>().ToList();
                foreach (var heading in new[] { "Shows", "Changes", "Try it" })
                    if (!labels.Any(label => label.text == heading))
                        throw new InvalidOperationException("Missing caption line " + heading);
                capture.ActiveTextures = scroll.Query<StudioPreview>().ToList().Count(p => p.Sheet != null);
                capture.Caption = caption.text;
                capture.Frame = preview.ShownFrame;
                capture.SheetWidth = preview.Sheet.width;
                capture.SheetHeight = preview.Sheet.height;
                CaptureCard(capture, bounds, preview.worldBound);
                capture.Status = "captured";
                Debug.Log("STUDIO_CARD " + capture.Title + " loaded, " + capture.ActiveTextures + " visible textures");
            }
            catch (Exception error)
            {
                capture.Error = error.GetBaseException().Message;
                capture.Status = "failed";
                Debug.LogError("STUDIO_PILOT " + capture.Title + " " + capture.Error);
            }
            try
            {
                Next();
            }
            catch (IOException error)
            {
                Close();
                Debug.LogError("STUDIO_PILOT Cannot write its capture manifest. " + error.Message);
                EditorApplication.Exit(2);
            }
        }

        VisualElement FindCard(string title)
        {
            var candidates = scroll.Query<VisualElement>("studio-card").ToList();
            var matches = candidates.Where(item => Matches(item.Q<Label>("studio-title"), title)).ToList();
            if (matches.Count == 0)
                matches = candidates.Where(item => item.Query<Label>().ToList().Any(label =>
                    label.name != "studio-caption" && Matches(label, title))).ToList();
            if (matches.Count != 1)
                throw new InvalidOperationException("Expected one Studio card for " + title + ", found " + matches.Count + ".");
            return matches[0];
        }

        static bool Matches(Label label, string title) =>
            label != null && string.Equals(label.text?.Trim(), title, StringComparison.OrdinalIgnoreCase);

        static bool Contains(Rect outer, Rect inner) => inner.width > 1 && inner.height > 1 &&
            inner.xMin >= outer.xMin - 2 && inner.yMin >= outer.yMin - 2 &&
            inner.xMax <= outer.xMax + 2 && inner.yMax <= outer.yMax + 2;

        void CheckDeadline(string issue)
        {
            if (EditorApplication.timeSinceStartup >= deadline) throw new TimeoutException(issue);
        }

        void CaptureCard(Capture capture, Rect cardBounds, Rect previewBounds)
        {
            var toolkit = typeof(VisualElement).Assembly;
            var basePanel = toolkit.GetType("UnityEngine.UIElements.BaseVisualElementPanel", true);
            var scale = (float)basePanel.GetProperty("scaledPixelsPerPoint", Instance).GetValue(panel);
            var panelBounds = panel.visualTree.worldBound;
            var width = Mathf.CeilToInt(panelBounds.width * scale);
            var height = Mathf.CeilToInt(panelBounds.height * scale);
            if (width <= 1 || height <= 1 || width > 4096 || height > 4096)
                throw new InvalidOperationException("The Studio panel geometry is invalid for an offscreen capture.");
            var crop = Pixels(cardBounds, panelBounds, scale, width, height);
            var preview = Pixels(previewBounds, panelBounds, scale, width, height);
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                Method(panel.GetType(), "Repaint", Instance).Invoke(panel, null);
                var render = Method(basePanel, "TryRenderIntoTexture", Instance, typeof(RenderTexture));
                if (!(bool)render.Invoke(panel, new object[] { target }))
                    throw new InvalidOperationException("The Editor panel did not render into the capture texture.");
                RenderTexture.active = target;
                image = new Texture2D(crop.width, crop.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(crop.x, crop.y, crop.width, crop.height), 0, 0, false);
                VerifyPreviewPixels(image, preview, crop);
                var png = image.EncodeToPNG();
                if (png == null || png.Length <= 8) throw new IOException("The cropped Editor panel did not encode as PNG.");
                var file = capture.Title.ToLowerInvariant().Replace(' ', '-') + ".png";
                File.WriteAllBytes(Path.Combine(output, file), png);
                capture.Image = file;
                capture.Width = crop.width;
                capture.Height = crop.height;
            }
            finally
            {
                RenderTexture.active = previous;
                if (image != null) Object.DestroyImmediate(image);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        static RectInt Pixels(Rect bounds, Rect panel, float scale, int width, int height)
        {
            int left = Mathf.Clamp(Mathf.FloorToInt((bounds.xMin - panel.xMin) * scale), 0, width);
            int right = Mathf.Clamp(Mathf.CeilToInt((bounds.xMax - panel.xMin) * scale), 0, width);
            int top = Mathf.Clamp(Mathf.FloorToInt((bounds.yMin - panel.yMin) * scale), 0, height);
            int bottom = Mathf.Clamp(Mathf.CeilToInt((bounds.yMax - panel.yMin) * scale), 0, height);
            return new RectInt(left, height - bottom, right - left, bottom - top);
        }

        static void VerifyPreviewPixels(Texture2D image, RectInt preview, RectInt crop)
        {
            var pixels = image.GetPixels32();
            var colours = new HashSet<int>();
            var left = Mathf.Max(0, preview.xMin - crop.xMin + preview.width / 5);
            var right = Mathf.Min(crop.width, preview.xMax - crop.xMin - preview.width / 5);
            var low = Mathf.Max(0, preview.yMin - crop.yMin + preview.height / 5);
            var high = Mathf.Min(crop.height, preview.yMax - crop.yMin - preview.height / 5);
            for (var y = low; y < high && colours.Count < 16; y += 2)
                for (var x = left; x < right && colours.Count < 16; x += 2)
                {
                    var pixel = pixels[y * crop.width + x];
                    if (pixel.a != 0) colours.Add(pixel.r << 16 | pixel.g << 8 | pixel.b);
                }
            if (colours.Count < 16) throw new InvalidOperationException("The rendered preview pixels were transparent or nearly uniform.");
        }

        double scrollStart, nextFrame, previousTick;
        readonly List<double> intervals = new List<double>();
        readonly List<double> costs = new List<double>();
        int maximumLive;
        int blankFrames;

        bool ScrollFrame()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now < nextFrame) return true;
            if (scrollStart == 0) scrollStart = nextFrame = now;
            var t = now - scrollStart;
            if (t > 24 && intervals.Count > 0)
            {
                costs.Sort();
                intervals.Sort();
                var summary = FormattableString.Invariant($"STUDIO_SCROLL batch at 60Hz target, warm disk cache, {intervals.Count} frames, elapsed={t:F2}s, interval median={intervals[intervals.Count/2]:F2}ms p95={intervals[intervals.Count*95/100]:F2}ms max={intervals.Last():F2}ms, panel CPU median={costs[costs.Count/2]:F2}ms p95={costs[costs.Count*95/100]:F2}ms, peak live textures={maximumLive}, frames without a sheet={blankFrames}");
                Debug.Log(summary);
                File.WriteAllText(Path.Combine(output, "scroll.txt"), summary);
                return false;
            }
            if (previousTick > 0) intervals.Add((now - previousTick)*1000);
            previousTick = now;
            nextFrame = Math.Max(nextFrame + 1.0/60, now);
            var started = System.Diagnostics.Stopwatch.StartNew();
            scroll.scrollOffset = new Vector2(0, scroll.verticalScroller.highValue * Mathf.Abs(1 - (float)(t/12)));
            Method(panel.GetType(), "TickSchedulingUpdaters", Instance).Invoke(panel, null);
            Method(panel.GetType(), "Repaint", Instance).Invoke(panel, null);
            var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                var basePanel = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.BaseVisualElementPanel", true);
                var render = Method(basePanel, "TryRenderIntoTexture", Instance, typeof(RenderTexture));
                if (!(bool)render.Invoke(panel, new object[] { target })) throw new InvalidOperationException("Cannot render scroll.");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
            costs.Add(started.Elapsed.TotalMilliseconds);
            var live = scroll.Query<StudioPreview>().ToList().Count(p => p.Sheet != null);
            maximumLive = Math.Max(maximumLive, live);
            if (live == 0) blankFrames++;
            return true;
        }

        void Next()
        {
            index++;
            card = null;
            firstFrame = -1;
            advanced = false;
            deadline = EditorApplication.timeSinceStartup + WaitSeconds;
            Save();
        }

        void Save() => File.WriteAllText(Path.Combine(output, "manifest.json"), JsonUtility.ToJson(report, true));

        void Close()
        {
            EditorApplication.update -= Tick;
            StudioPreview.Animate = previousAnimate;
            if (Application.isBatchMode)
            {
                (panel as IDisposable)?.Dispose();
                if (window != null) Object.DestroyImmediate(window);
            }
            else if (window != null) window.Close();
        }
    }
}
