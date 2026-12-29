using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Platformer/Crouch")]
    public sealed class PyCrouchBinding : PyBodyTarget<CrouchClip>
    {
        internal override void Route(in TlFrame<CrouchClip> sample, PySceneWorld host, int index) =>
            PhysicsWindow.Write(in sample, ref host.Abilities(index));
    }
}
