using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Studio.Editor
{
    [Serializable]
    public sealed class StudioCaption
    {
        public float start;
        public float end;
        public string text;
    }

    [Serializable]
    public sealed class StudioMedia
    {
        public string kind;
        public string url;
        public string title;
        public float seconds;
        public bool captionAtTop;
        public StudioCaption[] captions;

        public bool IsVideo => kind == "video";
        public float Duration => seconds > 0 && seconds <= 10 ? seconds : 4;

        public string CaptionAt(float time)
        {
            if (captions != null)
                foreach (var caption in captions)
                    if (caption != null && time >= caption.start && time < caption.end)
                        return caption.text ?? "";
            return "";
        }
    }

    [Serializable]
    public sealed class StudioCard
    {
        public string sample;
        public string scene;
        public string shows;
        public string changes;
        public string tryIt;
        public StudioMedia[] media;

        public IEnumerable<StudioMedia> Playlist()
        {
            if (media == null) yield break;
            var first = media.FirstOrDefault(item => item != null && item.IsVideo);
            if (first != null) yield return first;
            foreach (var item in media)
                if (item != null && item != first && (item.IsVideo || item.kind == "image"))
                    yield return item;
        }
    }

    [Serializable]
    public sealed class StudioManifest
    {
        public StudioCard[] demos;

        public static StudioManifest Load(string root)
        {
            var file = Path.Combine(root, "studio-demos.json");
            try
            {
                if (File.Exists(file) && new FileInfo(file).Length <= 1024 * 1024)
                    return JsonUtility.FromJson<StudioManifest>(File.ReadAllText(file));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException) { }
            return null;
        }

        public IEnumerable<StudioCard> Find(string sample) =>
            (demos ?? Array.Empty<StudioCard>()).Where(card => card != null && card.sample == sample);

        public StudioCard Match(string sample, string scene)
        {
            var name = Path.GetFileNameWithoutExtension(scene);
            return Find(sample).FirstOrDefault(card => Path.GetFileNameWithoutExtension(card.scene) == name);
        }

        public static Dictionary<string, StudioManifest> Installed()
        {
            var manifests = new Dictionary<string, StudioManifest>();
            foreach (var package in PackageInfo.GetAllRegisteredPackages())
            {
                var manifest = Load(package.resolvedPath);
                if (manifest != null) manifests[package.name] = manifest;
            }
            return manifests;
        }
    }
}
