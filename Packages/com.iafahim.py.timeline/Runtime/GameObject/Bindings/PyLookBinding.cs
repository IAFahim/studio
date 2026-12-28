using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Platformer/Look")]
    public sealed class PyLookBinding : PyBodyTarget<LookClip>
    {
        internal override void Route(in TlFrame<LookClip> sample, PySceneWorld host, int index) =>
            PhysicsWindow.Write(in sample, ref host.Abilities(index));
    }
}
