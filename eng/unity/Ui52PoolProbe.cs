using System;
using UnityEngine;
using UnityEngine.Pool;

namespace Studio.Diagnostics
{
    public static class Ui52PoolProbe
    {
        public static void Run()
        {
            if (Application.platform != RuntimePlatform.LinuxEditor ||
                Application.unityVersion != "7000.0.0a22" || IntPtr.Size != 8)
                throw new InvalidOperationException("UI52 probe requires the historical Linux x64 Editor.");

            var objects = new object[13];
            var deltas = new long[objects.Length];
            var pool = new ObjectPool<object>(() => new object(),
                actionOnRelease: _ => { }, maxSize: 32);
            try
            {
                for (var i = 0; i < objects.Length; i++)
                    objects[i] = pool.Get();
                if (pool.CountAll != objects.Length || pool.CountInactive != 0)
                    throw new InvalidOperationException("The public pool did not acquire thirteen active objects.");

                for (var i = 0; i < objects.Length; i++)
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    pool.Release(objects[i]);
                    deltas[i] = GC.GetAllocatedBytesForCurrentThread() - before;
                    if (pool.CountInactive != i + 1)
                        throw new InvalidOperationException("The public pool did not retain every distinct object.");
                }

                Debug.Log("UI52_POOL_BYTES editor=" + Application.unityVersion +
                    " pointer=" + IntPtr.Size + " defaultCapacity=10 maxSize=32 releases=" +
                    objects.Length + " bytes=" + string.Join(",", deltas));
            }
            finally
            {
                pool.Dispose();
            }
        }
    }
}
