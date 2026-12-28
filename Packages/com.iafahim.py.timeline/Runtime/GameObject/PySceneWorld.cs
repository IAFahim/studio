using System;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Py.Timeline.GameObject.Tests")]

namespace Py.Timeline
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Scene World")]
    public sealed class PySceneWorld : MonoBehaviour
    {
        PySceneBody[] bodies;
        PhysicsPlayback simulation;

        public bool Running => simulation != null;
        public long Steps => simulation?.Tick ?? 0;

        internal void Load(uint rate)
        {
            if (!isActiveAndEnabled) throw new InvalidOperationException("Py: enable Scene World before playback.");
            if (Running) throw new InvalidOperationException("Py: this world is already playing. Stop its first director or use a separate Scene World.");
            bodies = GetComponentsInChildren<PySceneBody>();
            var actors = new PhysicsActor[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (!body.isActiveAndEnabled || body.GetComponentInParent<PySceneWorld>() != this || body.Scene != null)
                    throw new InvalidOperationException($"Py: enable {body.name} and keep each body under one Scene World.");
                actors[i] = body.Describe();
            }
            simulation = new PhysicsPlayback(actors, rate);
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                body.Index = i;
                body.Authored = actors[i].Start;
                body.Scene = this;
            }
        }

        internal ref PhysicsInput Commands(int index) => ref simulation.Input(index);
        internal bool Grounded(int index) => simulation.Grounded(index);

        internal void Advance(int tick)
        {
            if (simulation == null) return;
            if (tick != simulation.Tick) throw new InvalidOperationException("Py: evaluate continuous ticks or reset the physics world before a seek.");
            simulation.Step();
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (body == null || body.Scene != this)
                {
                    Unload();
                    return;
                }
                if (body.Role != PhysicsRole.Static) body.Present(simulation.PoseAt(i));
            }
        }

        internal void Rewind()
        {
            if (simulation == null || simulation.Tick == 0) return;
            simulation.Reset();
            Restore();
        }

        void Restore()
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (body != null && body.Scene == this && body.Role != PhysicsRole.Static) body.Present(body.Authored);
            }
        }

        internal void Unload()
        {
            if (simulation == null) return;
            simulation.Dispose();
            simulation = null;
            Restore();
            foreach (var body in bodies)
                if (body != null && body.Scene == this)
                    body.Scene = null;
            bodies = null;
        }

        void OnDisable() => Unload();
    }
}
