using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Platformer/Dash")]
    public sealed class PyDashBinding : PyBodyTarget<DashClip>
    {
        internal override void Route(in TlFrame<DashClip> sample, PySceneWorld host, int index) =>
            PhysicsWindow.Write(in sample, ref host.Abilities(index));
    }
}
