using System;
using Tl;
using Tl.Unity;
using UnityEngine;

namespace Py.Timeline
{
    public abstract class PyBodyTarget<T> : TlBinding<T> where T : unmanaged
    {
        PySceneBody body;
        PySceneWorld world;

        public sealed override ITlTickEnd TickEnd
        {
            get
            {
                var target = GetComponent<PySceneBody>();
                var parent = GetComponentInParent<PySceneWorld>();
                if (!isActiveAndEnabled || target == null || !target.isActiveAndEnabled || parent == null)
                    throw new InvalidOperationException($"Py: enable {name} with a Scene Body under a Scene World.");
                if (world != null && world.Claimed && world != parent)
                    throw new InvalidOperationException($"Py: stop the previous director before moving {name} between worlds.");
                try
                {
                    PhysicsWindow.Validate(default(T), target.Describe(), typeof(T).Name);
                }
                catch (ArgumentException issue)
                {
                    throw new InvalidOperationException(issue.Message, issue);
                }
                body = target;
                world = parent;
                return parent;
            }
        }

        public sealed override void ResetState() { }

        protected sealed override void Apply(in T value, int tick, int within, int length)
        {
            if (world == null || !world.Receiving || body == null || body.Scene != world) return;
            var flags = within == 0 ? FrameFlags.ClipStart : FrameFlags.None;
            if (within + 1 == length) flags |= FrameFlags.ClipEnd;
            var sample = new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, value, (ushort)tick,
                (ushort)length, (ushort)within, 0, flags));
            Route(in sample, world, body.Index);
        }

        internal abstract void Route(in TlFrame<T> sample, PySceneWorld host, int index);
    }

    public abstract class PySceneBinding<T> : PyBodyTarget<T> where T : unmanaged
    {
        internal sealed override void Route(in TlFrame<T> sample, PySceneWorld host, int index) =>
            Write(in sample, ref host.Commands(index));

        internal abstract void Write(in TlFrame<T> sample, ref PhysicsInput input);
    }
}
