using System;
using System.Linq;
using NUnit.Framework;
using Studio.Authoring;
using UnityEditor;

namespace Studio.Editor.Tests
{
    public sealed class StudioVisitMenuTests
    {
        [Test]
        public void DirectSceneMenusAreDisabledDuringADemoVisit()
        {
            var paths = new[]
            {
                "Studio/Build Animation Studio",
                "Studio/Build Motion Matching Demo",
                "Studio/Enable Motion Matching Foot Lock",
                "Studio/Build Py Timeline Demo",
                "Studio/Build Py Joint Demo",
                "Studio/Build Py Drive Demo",
                "Studio/Build Py Runner Demo",
                "Studio/Build Py Post Demo"
            };
            var items = (from method in TypeCache.GetMethodsWithAttribute<MenuItem>()
                         from MenuItem item in method.GetCustomAttributes(typeof(MenuItem), false)
                         where paths.Contains(item.menuItem)
                         select (item, method)).ToArray();
            Assert.IsFalse(DemoScenes.HasDemo, "Unload the current demo before running this test.");
            var validators = paths.Select(path =>
            {
                Assert.AreEqual(1, items.Count(entry => entry.item.menuItem == path && !entry.item.validate), path);
                var matches = items.Where(entry => entry.item.menuItem == path && entry.item.validate).ToArray();
                Assert.AreEqual(1, matches.Length, path);
                return matches[0].method.CreateDelegate<Func<bool>>();
            }).ToArray();

            const string key = "Studio.Authoring.DemoScenes";
            try
            {
                Assert.IsTrue(validators.All(validate => validate()));
                SessionState.SetString(key, "{}");
                Assert.IsTrue(DemoScenes.HasDemo);
                Assert.IsFalse(validators.Any(validate => validate()));
            }
            finally
            {
                SessionState.EraseString(key);
            }
            Assert.IsTrue(validators.All(validate => validate()));
        }
    }
}
