using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Platformer/ToggleFlight")]
    public sealed class PyToggleFlightBinding : PyBodyTarget<ToggleFlightClip>
    {
        internal override void Route(in TlFrame<ToggleFlightClip> sample, PySceneWorld host, int index) =>
            PhysicsWindow.Write(in sample, ref host.Abilities(index));
    }
}
