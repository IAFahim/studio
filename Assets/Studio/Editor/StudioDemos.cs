using UnityEngine;

namespace Studio.Editor
{
    public static class StudioDemos
    {
        public static void MeasureLoops() => Studio.Frent.Probe.LoopShapes.Run("editor");

        public static void ConfirmCompilation()
            => Debug.Log("STUDIO_COMPILE Loaded the Studio Editor assembly in Unity " + Application.unityVersion);
    }
}
