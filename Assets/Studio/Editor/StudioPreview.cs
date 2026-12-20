using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Studio.Editor
{
    public sealed class StudioPreview : VisualElement
    {
        public const string Folder = "Assets/Studio/Editor/Previews";
        public const int FrameWidth = 400;
        public const int FrameHeight = 224;
        public const int Columns = 5;
        public const int Rows = 8;
        public const int Frames = Columns * Rows;
        public const int FramesPerSecond = 10;
        const string AnimateKey = "Studio.AnimatePreviews";

        public static bool Animate
        {
            get => EditorPrefs.GetBool(AnimateKey, true);
            set => EditorPrefs.SetBool(AnimateKey, value);
        }

        readonly string path;
        readonly Image image = new Image { scaleMode = ScaleMode.StretchToFill };
        int shown = -1;

        StudioPreview(string path)
        {
            this.path = path;
            name = "studio-preview";
            style.width = FrameWidth;
            style.maxWidth = Length.Percent(100);
            style.aspectRatio = new Ratio((float)FrameWidth / FrameHeight);
            style.flexShrink = 0f;
            style.marginTop = 2f;
            style.marginBottom = 4f;
            style.backgroundColor = new Color(0f, 0f, 0f, 0.25f);
            image.style.flexGrow = 1f;
            Add(image);
            schedule.Execute(ShowCurrentFrame).Every(1000 / FramesPerSecond);
        }

        public Texture Sheet => image.image;
        public int ShownFrame => shown;

        public static string PathOf(string library, string scene) =>
            Folder + "/" + library + " - " + System.IO.Path.GetFileNameWithoutExtension(scene) + ".jpg";

        public static StudioPreview For(string library, string scene)
        {
            var path = PathOf(library, scene);
            return AssetDatabase.AssetPathExists(path) ? new StudioPreview(path) : null;
        }

        public static Rect FrameRect(int frame) =>
            new Rect((float)(frame % Columns) / Columns, 1f - (frame / Columns + 1f) / Rows, 1f / Columns, 1f / Rows);

        void ShowCurrentFrame()
        {
            if (!OnScreen())
            {
                if (image.image != null) image.image = null;
                return;
            }
            if (image.image == null)
            {
                image.image = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                shown = -1;
                if (image.image == null) return;
            }

            var moving = Animate && !EditorApplication.isPlayingOrWillChangePlaymode;
            var frame = moving ? (int)(EditorApplication.timeSinceStartup * FramesPerSecond % Frames) : Math.Max(shown, 0);
            if (frame == shown) return;
            shown = frame;
            image.uv = FrameRect(frame);
        }

        bool OnScreen()
        {
            var page = GetFirstAncestorOfType<ScrollView>();
            return page == null || page.contentViewport.worldBound.Overlaps(worldBound);
        }
    }
}
