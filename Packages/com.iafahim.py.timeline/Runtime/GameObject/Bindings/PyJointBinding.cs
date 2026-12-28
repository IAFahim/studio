using System;
using Tl;
using Tl.Unity;
using UnityEngine;

namespace Py.Timeline
{
    public abstract class PyJointBinding<T> : TlBinding<T> where T : unmanaged
    {
        PySceneJoint joint;
        PySceneWorld world;

        public sealed override ITlTickEnd TickEnd
        {
            get
            {
                var target = GetComponent<PySceneJoint>();
                var parent = GetComponentInParent<PySceneWorld>();
                if (!isActiveAndEnabled || target == null || !target.isActiveAndEnabled || parent == null)
                    throw new InvalidOperationException($"Py: enable {name} with a Scene Joint under a Scene World.");
                if (world != null && world.Claimed && world != parent)
                    throw new InvalidOperationException($"Py: stop the previous director before moving {name} between worlds.");
                joint = target;
                world = parent;
                return parent;
            }
        }

        public sealed override void ResetState() { }

        protected sealed override void Apply(in T value, int tick, int within, int length)
        {
            if (world == null || !world.Receiving || joint == null || joint.Scene != world) return;
            var flags = within == 0 ? FrameFlags.ClipStart : FrameFlags.None;
            if (within + 1 == length) flags |= FrameFlags.ClipEnd;
            var sample = new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, value, (ushort)tick,
                (ushort)length, (ushort)within, 0, flags));
            Write(in sample, ref world.JointInput(joint.Index));
        }

        internal abstract void Write(in TlFrame<T> sample, ref JointCommand input);
    }
}
