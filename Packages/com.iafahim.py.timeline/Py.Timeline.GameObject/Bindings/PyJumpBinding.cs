using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Jump")]
    public sealed class PyJumpBinding : PySceneBinding<JumpClip>
    {
        internal override void Write(in TlFrame<JumpClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
