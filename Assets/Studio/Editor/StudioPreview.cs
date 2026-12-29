using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

[assembly: InternalsVisibleTo("Studio.Editor.Tests")]

namespace Studio.Editor
{
    public sealed class StudioPreview : VisualElement
    {
        public const string Folder = "Logs/previews";
        public const int MaxWidth = 640;
        public const int FrameWidth = 400;
        public const int FrameHeight = 224;
        public const int Columns = 5;
        public const int Rows = 8;
        public const int Frames = Columns * Rows;
        const string AnimateKey = "Studio.AnimatePreviews";

        public static bool Animate
        {
            get => EditorPrefs.GetBool(AnimateKey, true);
            set => EditorPrefs.SetBool(AnimateKey, value);
        }

        readonly StudioMediaCache cache;
        readonly StudioMedia[] items;
        readonly IVisualElementScheduledItem timer;
        readonly VisualElement strip = new VisualElement();
        readonly Image image = new Image { scaleMode = ScaleMode.ScaleToFit };
        readonly Label placeholder = new Label("No preview") { name = "studio-placeholder" };
        readonly Label caption = new Label { name = "studio-caption", enableRichText = false };
        CancellationTokenSource request;
        Task<byte[]> pending;
        Texture2D sheet;
        int selected, shown = -1;
        double elapsed, last;
        bool failed;

        public StudioPreview(StudioCard card, StudioMediaCache cache = null)
        {
            this.cache = cache ?? StudioMediaCache.Shared;
            items = card?.Playlist().ToArray() ?? Array.Empty<StudioMedia>();
            name = "studio-preview";
            style.width = Length.Percent(100);
            style.maxWidth = MaxWidth;
            style.flexShrink = 0;
            style.marginTop = 4;
            style.marginBottom = 6;
            var screen = new VisualElement();
            screen.style.aspectRatio = new Ratio((float)FrameWidth / FrameHeight);
            screen.style.backgroundColor = new Color(0.06f, 0.08f, 0.11f);
            image.style.flexGrow = 1;
            image.style.minHeight = 0;
            screen.Add(image);
            foreach (var label in new[] { placeholder, caption })
            {
                label.style.position = Position.Absolute;
                label.style.left = label.style.right = 0;
                label.style.bottom = 0;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.color = Color.white;
                screen.Add(label);
            }
            placeholder.style.top = 0;
            caption.style.backgroundColor = new Color(0.02f, 0.04f, 0.07f, 0.88f);
            caption.style.paddingTop = caption.style.paddingBottom = 5;
            caption.style.fontSize = 13;
            caption.style.whiteSpace = WhiteSpace.Normal;
            caption.style.display = DisplayStyle.None;
            Add(screen);
            if (items.Length > 1)
            {
                strip.style.marginTop = 3;
                strip.style.flexDirection = FlexDirection.Row;
                strip.style.flexWrap = Wrap.Wrap;
                for (var i = 0; i < items.Length; i++)
                {
                    var index = i;
                    var item = items[i];
                    var button = new Button(() => Select(index))
                    {
                        text = string.IsNullOrWhiteSpace(item.title) ? (item.IsVideo ? "Loop " : "Image ") + (index + 1) : item.title,
                        enableRichText = false
                    };
                    button.style.minWidth = 64;
                    button.SetEnabled(i != 0);
                    strip.Add(button);
                }
                Add(strip);
            }
            if (items.Length == 0) return;
            RegisterCallback<DetachFromPanelEvent>(_ => Release());
            timer = schedule.Execute(Tick).Every(100);
        }

        internal void SetFiltered(bool hidden)
        {
            if (timer == null) return;
            if (!hidden)
            {
                timer.Resume();
                return;
            }
            timer.Pause();
            UpdatePreview(false);
        }

        public Texture Sheet => sheet;
        public int ShownFrame => shown;

        public static string PathOf(string library, string scene) =>
            Folder + "/" + library + " - " + Path.GetFileNameWithoutExtension(scene) + ".jpg";

        public static Rect FrameRect(int frame) =>
            new Rect((float)(frame % Columns) / Columns, 1f - (frame / Columns + 1f) / Rows, 1f / Columns, 1f / Rows);

        void Select(int index)
        {
            Release();
            strip[selected].SetEnabled(true);
            selected = index;
            strip[selected].SetEnabled(false);
            failed = false;
        }

        void Release()
        {
            request?.Cancel();
            request?.Dispose();
            request = null;
            pending = null;
            image.image = null;
            if (sheet != null) UnityEngine.Object.DestroyImmediate(sheet);
            sheet = null;
            shown = -1;
            placeholder.style.display = DisplayStyle.Flex;
            caption.style.display = DisplayStyle.None;
        }

        void Tick()
        {
            var page = GetFirstAncestorOfType<ScrollView>();
            UpdatePreview(worldBound.height > 0 && (page == null || page.contentViewport.worldBound.Overlaps(worldBound)));
        }

        internal void UpdatePreview(bool visible)
        {
            if (items.Length == 0) return;
            if (!visible)
            {
                failed = false;
                if (sheet != null || pending != null) Release();
                return;
            }
            if (failed) return;
            var item = items[selected];
            if (sheet == null)
            {
                if (pending == null)
                {
                    request = new CancellationTokenSource();
                    pending = cache.Read(item.url, request.Token);
                }
                if (!pending.IsCompleted) return;
                var data = pending.Status == TaskStatus.RanToCompletion ? pending.Result : null;
                if (pending.IsFaulted) _ = pending.Exception;
                pending = null;
                if (data == null || !Decode(data, item.IsVideo))
                {
                    if (data != null) cache.Forget(item.url);
                    failed = true;
                    Release();
                    return;
                }
                caption.style.top = item.captionAtTop ? 0 : new StyleLength(StyleKeyword.Auto);
                caption.style.bottom = item.captionAtTop ? new StyleLength(StyleKeyword.Auto) : 0;
                image.image = sheet;
                placeholder.style.display = DisplayStyle.None;
                last = EditorApplication.timeSinceStartup;
                elapsed = 0;
            }

            if (!item.IsVideo)
            {
                image.uv = new Rect(0, 0, 1, 1);
                return;
            }
            var now = EditorApplication.timeSinceStartup;
            if (Animate && !EditorApplication.isPlayingOrWillChangePlaymode)
                elapsed = (elapsed + now - last) % item.Duration;
            last = now;
            var frame = (int)(elapsed * Frames / item.Duration);
            if (frame != shown)
            {
                shown = frame;
                image.uv = FrameRect(frame);
                image.MarkDirtyRepaint();
            }
            var line = item.CaptionAt((float)elapsed);
            caption.text = line;
            caption.style.display = line.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        bool Decode(byte[] data, bool video)
        {
            sheet = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            if (!ImageConversion.LoadImage(sheet, data, true)) return false;
            sheet.wrapMode = TextureWrapMode.Clamp;
            return !video || (sheet.width == Columns * FrameWidth && sheet.height == Rows * FrameHeight);
        }
    }
}
