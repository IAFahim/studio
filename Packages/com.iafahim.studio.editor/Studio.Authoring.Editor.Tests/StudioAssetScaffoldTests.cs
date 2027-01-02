using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Studio.Authoring.Tests
{
    public sealed class StudioAssetScaffoldTests
    {
        sealed class DummySettings : ScriptableObject
        {
            public int Value;
        }

        string root;

        [SetUp]
        public void SetUp()
        {
            root = "Assets/StudioScaffoldTest_" + Guid.NewGuid().ToString("N");
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(root) && AssetDatabase.IsValidFolder(root))
                AssetDatabase.DeleteAsset(root);
        }

        [Test]
        public void EnsureFolderCreatesNestedFolders()
        {
            var nested = root + "/A/B/C";
            StudioAssetScaffold.EnsureFolder(nested);
            Assert.IsTrue(AssetDatabase.IsValidFolder(nested));
        }

        [Test]
        public void LoadOrCreateAssetPreservesExistingEdits()
        {
            var path = root + "/Data/Dummy.asset";
            var created = StudioAssetScaffold.LoadOrCreateAsset<DummySettings>(path, a => a.Value = 17);
            Assert.IsNotNull(created);
            Assert.AreEqual(17, created.Value);

            created.Value = 99;
            StudioAssetScaffold.SaveDirtyAssets(created);

            var reloaded = StudioAssetScaffold.LoadOrCreateAsset<DummySettings>(path, a => a.Value = 1);
            Assert.AreSame(created, reloaded);
            Assert.AreEqual(99, reloaded.Value);
        }

        [Test]
        public void LoadOrCreatePanelSettingsAssignsThemeStyleSheet()
        {
            var themePath = root + "/UI/Theme.asset";
            var panelPath = root + "/UI/Panel.asset";
            var panel = StudioAssetScaffold.LoadOrCreatePanelSettings(panelPath, themePath, PanelScaleMode.ConstantPixelSize, 1280, 720);
            Assert.IsNotNull(panel);
            Assert.IsNotNull(panel.themeStyleSheet);
            Assert.AreEqual(PanelScaleMode.ConstantPixelSize, panel.scaleMode);
            Assert.AreEqual(new Vector2Int(1280, 720), panel.referenceResolution);
        }
    }
}
