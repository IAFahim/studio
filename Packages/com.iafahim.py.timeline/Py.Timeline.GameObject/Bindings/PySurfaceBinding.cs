using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Surface")]
    public sealed class PySurfaceBinding : PySceneBinding<SurfaceClip>
    {
        internal override void Write(in TlFrame<SurfaceClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
