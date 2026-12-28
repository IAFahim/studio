using System;
using UnityEngine;
using Tl.Unity;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Py.Timeline.GameObject.Tests")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Py.Timeline.Scene.Editor")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Py.Timeline.Scene.Editor.Tests")]

namespace Py.Timeline
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Scene World")]
    public sealed class PySceneWorld : MonoBehaviour, ITlTickEnd
    {
        PySceneBody[] bodies;
        PySceneJoint[] joints;
        PhysicsPlayback simulation;

        ManualSession owner;
        TlDirector clock;

        internal bool Claimed => clock != null;
        internal bool Receiving => Claimed && Running;

        bool ITlTickEnd.TryBeginTicks(TlDirector director, uint rate)
        {
            if (director == null || director.GetComponentInParent<PySceneWorld>() != this)
                throw new InvalidOperationException("Py: keep the Tl Director and all of its Physics targets under the same Scene World.");
            if (Running || Claimed) return false;
            Load(rate);
            clock = director;
            return true;
        }

        void ITlTickEnd.EndTick(TlDirector director, int tick, uint rate)
        {
            if (clock != director || !Running) return;
            if (simulation.Tick != tick)
            {
                Unload();
                return;
            }
            Advance(tick);
        }

        void ITlTickEnd.ResetTicks(TlDirector director)
        {
            if (clock == director) Rewind();
        }

        void ITlTickEnd.ReleaseTicks(TlDirector director)
        {
            if (!ReferenceEquals(clock, director)) return;
            clock = null;
            Unload();
        }

        public ManualSession StartManual(uint rate)
        {
            Load(rate);
            owner = new ManualSession(this);
            return owner;
        }

        public sealed class ManualSession : IDisposable
        {
            readonly PySceneWorld world;

            internal ManualSession(PySceneWorld world) => this.world = world;

            public bool Active => world != null && world.owner == this;

            public bool SetInput(PySceneBody target, in PhysicsInput input)
            {
                if (!Active) return false;
                if (target == null || target.Scene != world || world.bodies[target.Index] != target)
                {
                    Dispose();
                    return false;
                }
                world.Commands(target.Index) = input;
                return true;
            }

            public bool Step()
            {
                if (!Active) return false;
                world.Advance(world.Steps);
                return Active;
            }

            public bool Rewind()
            {
                if (!Active) return false;
                world.Rewind();
                return true;
            }

            public void Dispose()
            {
                if (Active) world.Unload();
            }
        }

        internal ulong Digest => simulation.Digest;
        public bool Running => simulation != null;
        public long Steps => simulation?.Tick ?? 0;

        internal PhysicsActor[] Describe(out PySceneBody[] roster)
        {
            if (!isActiveAndEnabled) throw new InvalidOperationException("Py: enable Scene World before playback.");
            if (Running || Claimed) throw new InvalidOperationException("Py: this world is already playing. Stop its first owner or use a separate Scene World.");
            roster = GetComponentsInChildren<PySceneBody>();
            if (roster.Length == 0) throw new InvalidOperationException("Py: add a Scene Body under Scene World before playback.");
            var actors = new PhysicsActor[roster.Length];
            for (int i = 0; i < roster.Length; i++)
            {
                var body = roster[i];
                if (!body.isActiveAndEnabled || body.GetComponentInParent<PySceneWorld>() != this || body.Scene != null)
                    throw new InvalidOperationException($"Py: enable {body.name} and keep each body under one Scene World.");
                actors[i] = body.Describe();
            }
            return actors;
        }

        internal PhysicsJoint[] DescribeJoints(PySceneBody[] roster, out PySceneJoint[] links)
        {
            links = GetComponentsInChildren<PySceneJoint>();
            if (links.Length == 0) return Array.Empty<PhysicsJoint>();
            var definitions = new PhysicsJoint[links.Length];
            for (int i = 0; i < links.Length; i++)
            {
                var joint = links[i];
                if (!joint.isActiveAndEnabled || joint.GetComponentInParent<PySceneWorld>() != this || joint.Scene != null)
                    throw new InvalidOperationException($"Py: enable {joint.name} under one Scene World.");
                definitions[i] = joint.Describe(roster);
            }
            return definitions;
        }

        internal void Load(uint rate)
        {
            var actors = Describe(out var roster);
            var definitions = DescribeJoints(roster, out var links);
            simulation = new PhysicsPlayback(actors, rate, definitions);
            joints = links;
            for (int i = 0; i < links.Length; i++)
            {
                var joint = links[i];
                joint.Index = i;
                joint.BoundA = joint.BodyA;
                joint.BoundB = joint.BodyB;
                joint.BoundSlider = joint.Slider;
                joint.Scene = this;
            }
            bodies = roster;
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                body.Index = i;
                body.BoundRole = actors[i].Role;
                body.BoundPlatformer = body.Platformer;
                body.BoundAnchor = body.UseAnchor;
                body.Authored = actors[i].Start;
                body.Scene = this;
            }
        }

        internal ref AbilityCommand Abilities(int index) => ref simulation.Abilities(index);
        internal PhysicsPlayback Playback => simulation;
        internal ref JointCommand JointInput(int index) => ref simulation.JointInput(index);
        internal Joint JointAt(int index) => simulation.JointAt(index);

        internal ref PhysicsInput Commands(int index) => ref simulation.Input(index);
        internal bool Grounded(int index) => simulation.Grounded(index);

        internal void Advance(long tick)
        {
            if (simulation == null) return;
            if (tick != simulation.Tick) throw new InvalidOperationException("Py: evaluate continuous ticks or reset the physics world before a seek.");
            for (int i = 0; i < joints.Length; i++)
                if (joints[i] == null || !joints[i].Valid)
                {
                    Unload();
                    return;
                }
            simulation.Step();
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (body == null || body.Scene != this || !body.ProfileValid)
                {
                    Unload();
                    return;
                }
                if (body.BoundRole != PhysicsRole.Static) body.Present(simulation.PoseAt(i));
            }
        }

        internal void Rewind()
        {
            if (simulation == null) return;
            simulation.Reset();
            Restore();
        }

        void Restore()
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (body != null && body.Scene == this && body.BoundRole != PhysicsRole.Static) body.Present(body.Authored);
            }
        }

        internal void Unload()
        {
            if (simulation != null)
            {
                owner = null;
                simulation.Dispose();
                simulation = null;
                Restore();
            }
            if (Claimed || bodies == null) return;
            foreach (var body in bodies)
                if (body != null && body.Scene == this)
                    body.Scene = null;
            foreach (var joint in joints)
                if (joint != null && joint.Scene == this)
                {
                    joint.Scene = null;
                    joint.BoundA = joint.BoundB = null;
                }
            joints = null;
            bodies = null;
        }

        void OnDisable() => Unload();

        void OnDestroy()
        {
            clock = null;
            Unload();
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Studio/py/Create Manual Character Sample")]
        static void CreateSample()
        {
            var root = NewCharacterSample();
            UnityEditor.Undo.RegisterCreatedObjectUndo(root, "Create Py Characters");
            UnityEditor.Selection.activeGameObject = root;
        }

        internal static GameObject NewCharacterSample()
        {
            var root = new GameObject("Py Characters", typeof(PySceneWorld));
            Add("Floor", PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(20, 1, 10));
            Add("Wall", PhysicsRole.Static, new Vector3(4, 4, 0), new Vector3(1, 8, 8));
            Add("Runner", PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            Add("Partner", PhysicsRole.Character, new Vector3(0, 0, 2), new Vector3(1, 2, 1));

            return root;

            void Add(string label, PhysicsRole role, Vector3 origin, Vector3 size)
            {
                var actor = new GameObject(label);
                actor.transform.SetParent(root.transform, false);
                actor.transform.localPosition = origin;
                var body = actor.AddComponent<PySceneBody>();
                body.Role = role;
                body.Size = size;
                bool character = role == PhysicsRole.Character;
                var model = GameObject.CreatePrimitive(character ? PrimitiveType.Capsule : PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(model.GetComponent<Collider>());
                model.transform.SetParent(actor.transform, false);
                model.transform.localPosition = character ? Vector3.up : Vector3.zero;
                model.transform.localScale = character ? Vector3.one : size;
            }
        }
#endif
    }
}
