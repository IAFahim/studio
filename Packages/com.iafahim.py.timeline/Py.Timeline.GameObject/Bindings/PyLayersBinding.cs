using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Layers")]
    public sealed class PyLayersBinding : PySceneBinding<LayersClip>
    {
        internal override void Write(in TlFrame<LayersClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
