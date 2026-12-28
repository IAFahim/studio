using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Platformer/HoldJump")]
    public sealed class PyHoldJumpBinding : PyBodyTarget<HoldJumpClip>
    {
        internal override void Route(in TlFrame<HoldJumpClip> sample, PySceneWorld host, int index) =>
            PhysicsWindow.Write(in sample, ref host.Abilities(index));
    }
}
