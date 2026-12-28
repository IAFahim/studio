using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Vehicle/Handbrake")]
    public sealed class PyHandbrakeBinding : PySceneBinding<HandbrakeClip>
    {
        internal override void Write(in TlFrame<HandbrakeClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
