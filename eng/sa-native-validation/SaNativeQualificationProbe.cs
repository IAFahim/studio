using System;
using Unity.Burst;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Studio.Diagnostics
{
    public static class SaNativeQualificationProbe
    {
        public static void Run()
        {
            if (Application.platform != RuntimePlatform.LinuxEditor || !BurstCompiler.IsEnabled)
                throw new InvalidOperationException("Require Linux Editor and enabled native Burst compilation.");
            Debug.Log("SAQ_EDITOR\t" + Application.unityVersion + "\t" + SystemInfo.graphicsDeviceType + "\tBurstEnabled");
            foreach (var package in PackageInfo.GetAllRegisteredPackages())
                Debug.Log("SAQ_PACKAGE\t" + package.name + "\t" + package.version + "\t" + package.source + "\t" + package.resolvedPath);
            foreach (var assembly in CompilationPipeline.GetAssemblies(AssembliesType.Editor))
                if (assembly.name.StartsWith("SA.", StringComparison.Ordinal))
                    Debug.Log("SAQ_ASSEMBLY\t" + assembly.name);
            Debug.Log("SAQ_IDENTITY_COMPLETE");
        }
    }
}
