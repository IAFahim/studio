using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Studio.Authoring
{
    public static class StudioAssetScaffold
    {
        public static void EnsureFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                throw new ArgumentException("Asset path cannot be empty.", nameof(assetPath));
            var normalized = assetPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
                return;
            var parts = normalized.Split('/');
            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        public static T LoadOrCreateAsset<T>(string assetPath, Action<T> initialize = null) where T : ScriptableObject
        {
            var normalized = assetPath.Replace('\\', '/');
            var existing = AssetDatabase.LoadAssetAtPath<T>(normalized);
            if (existing != null)
                return existing;
            var slash = normalized.LastIndexOf('/');
            if (slash > 0)
                EnsureFolder(normalized.Substring(0, slash));
            var asset = ScriptableObject.CreateInstance<T>();
            initialize?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, normalized);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        public static ThemeStyleSheet LoadOrCreateThemeStyleSheet(string assetPath)
            => LoadOrCreateAsset<ThemeStyleSheet>(assetPath);

        public static PanelSettings LoadOrCreatePanelSettings(string panelPath, string themePath,
            PanelScaleMode scaleMode = PanelScaleMode.ScaleWithScreenSize, int referenceWidth = 1920, int referenceHeight = 1080)
        {
            var theme = LoadOrCreateThemeStyleSheet(themePath);
            var settings = LoadOrCreateAsset<PanelSettings>(panelPath, panel =>
            {
                panel.scaleMode = scaleMode;
                panel.referenceResolution = new Vector2Int(referenceWidth, referenceHeight);
                panel.themeStyleSheet = theme;
            });
            if (settings.themeStyleSheet == null)
            {
                settings.themeStyleSheet = theme;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
            return settings;
        }

        public static void SaveDirtyAssets(params UnityEngine.Object[] assets)
        {
            if (assets != null)
            {
                for (var i = 0; i < assets.Length; i++)
                {
                    if (assets[i] != null)
                        EditorUtility.SetDirty(assets[i]);
                }
            }
            AssetDatabase.SaveAssets();
        }

        public static void EnsureBuildScenes(params string[] scenePaths)
        {
            if (scenePaths == null || scenePaths.Length == 0)
                return;
            var updated = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var changed = false;
            for (var i = 0; i < scenePaths.Length; i++)
            {
                var path = scenePaths[i]?.Replace('\\', '/');
                if (string.IsNullOrEmpty(path))
                    continue;
                var found = false;
                for (var j = 0; j < updated.Count; j++)
                {
                    if (updated[j].path == path)
                    {
                        found = true;
                        if (!updated[j].enabled)
                        {
                            updated[j] = new EditorBuildSettingsScene(path, true);
                            changed = true;
                        }
                        break;
                    }
                }
                if (!found)
                {
                    updated.Add(new EditorBuildSettingsScene(path, true));
                    changed = true;
                }
            }
            if (changed)
                EditorBuildSettings.scenes = updated.ToArray();
        }
    }
}
