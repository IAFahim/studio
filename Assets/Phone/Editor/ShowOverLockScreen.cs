#if UNITY_ANDROID
using System.IO;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;

namespace Phone.Editor
{
    public sealed class ShowOverLockScreen : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) != PhoneBuild.App) return;
            string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
            var document = XDocument.Load(manifest);
            XNamespace android = "http://schemas.android.com/apk/res/android";
            foreach (var activity in document.Descendants("activity"))
            {
                if ((string)activity.Attribute(android + "name") != "com.unity3d.player.UnityPlayerGameActivity") continue;
                activity.SetAttributeValue(android + "showWhenLocked", "true");
                activity.SetAttributeValue(android + "turnScreenOn", "true");
            }

            document.Save(manifest);
        }
    }
}
#endif
