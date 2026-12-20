#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SA;
using SA.Tl;
using Unity.Entities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Studio.AnimationLab.Tests
{
    public sealed class ClipPanelTests
    {
        [UnityTest]
        public IEnumerator ChooseClipScrubHoldResumeAndReturnToTimeline()
        {
            var scene = AssetDatabase.FindAssets("Clip Switcher t:Scene", new[] { "Assets/Samples" })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(path => path.EndsWith("/Clip Switcher.unity"));
            if (!File.Exists(scene)) Assert.Ignore("Run Studio demo setup to import Clip Switcher.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var root = SceneManager.GetActiveScene().GetRootGameObjects()
                .Select(go => go.GetComponent<UIDocument>()).Single(ui => ui != null).rootVisualElement;
            var panel = root.Q("clip-switcher");
            Assert.NotNull(panel, "The imported Clip Switcher sample needs to be updated.");
            float deadline = Time.realtimeSinceStartup + 35;
            while (!panel.enabledSelf && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(panel.enabledSelf);
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            using var query = manager.CreateEntityQuery(ComponentType.ReadOnly<TimelineClip>(), ComponentType.ReadOnly<ClipState>());
            var rig = query.GetSingletonEntity();
            var list = panel.Q<ScrollView>("clips");
            var dance = list.Query<Button>().ToList().First(button => button.text == "Dance_Loop");
            Press(dance);
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(dance.text, panel.Q<Label>("playing").text);
            var slider = panel.Q<Slider>("position");
            Assert.LessOrEqual(panel.Q<Button>("pause").worldBound.yMax, slider.worldBound.yMin);
            Assert.Greater(slider.worldBound.height, 0);
            slider.value = .36f;
            yield return new WaitForSeconds(.3f);
            var step = manager.GetComponentData<TimelineScrubState>(rig);
            Assert.IsTrue(step.Scrubbing);
            var id = TimelineClipSystem.Find(manager.GetBuffer<ClipSource>(rig, true), manager.GetBuffer<ClipAsset>(rig, true), step.Clip);
            float Phase() => Playback.NormalizedTime(manager.GetBuffer<ClipState>(rig, true), 0, id);
            Assert.That(Phase(), Is.EqualTo(.36f).Within(.001f));
            slider.value = .61f;
            yield return new WaitForSeconds(.25f);
            Assert.That(Phase(), Is.EqualTo(.61f).Within(.001f));
            Press(panel.Q<Button>("pause"));
            yield return new WaitForSeconds(.5f);
            Assert.IsFalse(manager.GetComponentData<TimelineScrubState>(rig).Scrubbing);
            Assert.Greater(Mathf.Abs(Phase() - .61f), .001f);
            Press(panel.Q<Button>("timeline"));
            yield return new WaitForSeconds(.5f);
            Assert.AreNotEqual(dance.text, panel.Q<Label>("playing").text);
            Assert.AreEqual("Timeline playback", panel.Q<Label>("mode").text);
        }

        static void Press(Button button)
        {
            using var trigger = NavigationSubmitEvent.GetPooled();
            trigger.target = button;
            button.SendEvent(trigger);
        }
    }
}
#endif
