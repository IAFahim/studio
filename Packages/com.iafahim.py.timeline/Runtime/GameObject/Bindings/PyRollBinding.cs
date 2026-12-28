using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Platformer/Roll")]
    public sealed class PyRollBinding : PyBodyTarget<RollClip>
    {
        internal override void Route(in TlFrame<RollClip> sample, PySceneWorld host, int index) =>
            PhysicsWindow.Write(in sample, ref host.Abilities(index));
    }
}
