using Frent.Native;
using Frent.Native.UnityBridge;
using Unity.Burst;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public static class Check
    {
        /// <summary>A clean project that got the package from its Git link moves a world, as Burst code.</summary>
        public static void Run()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(FrentWorlds).Assembly);
            BurstCompiler.Options.EnableBurstCompileSynchronously = true;
            NativeWorld world = FrentWorlds.Create("Clean install");
            for (int i = 0; i < 5000; i++)
                world.CreateEntity(new Position { X = i }, new Velocity { X = 2f }, new RanAs());
            int main = Frame.Update(ref world, 0.5f), right = 0, row = 0;
            foreach (ChunkRun<Position, RanAs> run in world.Query<Position, RanAs>().Build().Chunks)
                for (int i = 0; i < run.Length; i++, row++)
                    right += run.Span1[i].X == row + 1f && run.Span2[i].Value == 2 ? 1 : 0;
            world.Dispose();
            bool ok = main == 2 && right == 5000 && package.source == UnityEditor.PackageManager.PackageSource.Git;
            Debug.Log("FRENT_INSTALL " + (ok ? "ok" : "FAIL") + ": " + package.name + " from " + package.source + " " + package.git?.hash
                + ", main thread ran as " + main + ", " + right + " of 5000 moved as Burst code");
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
