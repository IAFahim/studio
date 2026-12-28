using System.Linq;
using HumanoidClips.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ModelTests
{
    [Test]
    public void ImportedMotion()
    {
        foreach (var model in new[] { "UAL1_Standard.fbx", "UAL2_Standard.fbx" })
        {
            var path = HumanoidClipsImport.ModelsFolder + model;
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            var avatar = assets.OfType<Avatar>().Single();
            Assert.IsTrue(avatar.isHuman && avatar.isValid, path);
            var clips = assets.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            Assert.AreEqual(43, clips.Select(c => c.name).Distinct().Count(), path);
            Assert.IsTrue(clips.All(c => c.humanMotion && c.length > 0), path);
        }
    }
}
