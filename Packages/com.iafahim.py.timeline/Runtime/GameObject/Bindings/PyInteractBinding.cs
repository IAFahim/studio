using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Platformer/Interact")]
    public sealed class PyInteractBinding : PyBodyTarget<InteractClip>
    {
        internal override void Route(in TlFrame<InteractClip> sample, PySceneWorld host, int index) =>
            PhysicsWindow.Write(in sample, ref host.Abilities(index));
    }
}
