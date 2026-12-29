using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Shape")]
    public sealed class PyShapeBinding : PySceneBinding<ShapeClip>
    {
        internal override void Write(in TlFrame<ShapeClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
