using System;
using Py;

namespace Studio.PyDemo
{
    public enum YardTool { Boulder, Grenade, Arrow, Blast }

    [Serializable]
    public sealed class YardPhysics
    {
        public float WallMass = 2400f;
        public float Threshold = 300f;
        public float BondStrength = 600f;
        public float AnchorStrength = 900f;
        public int Seed = 52;
        public float BoulderMass = 300f;
        public float BoulderSpeed = 18f;
        public float BoulderRadius = 0.46f;
        public float ThrowDistance = 8f;
        public float GrenadeSpeed = 5.5f;
        public float Restitution = 0.5f;
        public float BlastRadius = 3.2f;
        public float BlastImpulse = 600f;
        public float ArrowSpeed = 42f;
        public float ArrowImpulse = 450f;
        public float CrateMass = 24f;
    }

    public sealed unsafe class SmashSimulation : IDisposable
    {
        public const int Glass = 2;
        public const int BrickCount = 48;
        public const int Shards = 24;
        public World World;
        public Destructibles Walls;
        public Projectiles Shots;
        public readonly int[] Crates = new int[6];
        public int Rock { get; private set; } = -1;
        public int Bounces { get; private set; }
        public int Bursts { get; private set; }
        public int ArrowHits { get; private set; }
        public bool CanReplay { get; private set; }
        public YardTool LastTool { get; private set; }
        public V3 Target { get; private set; }

        public int AnchoredBricks(int wall)
        {
            var item = Walls[wall];
            if (item.IsIntact) return 0;
            int count = 0;
            for (int i = item.FirstPiece; i < item.FirstPiece + item.PieceCount; i++)
                if (!World.BodyRef(Walls.PieceBodies.Ptr[i]).IsDynamic) count++;
            return count;
        }

        public ulong Digest => World.Digest() ^ Walls.Digest() ^ Shots.Digest();
        public event Action<V3, float> Impact;

        readonly YardPhysics tuning;
        VolumeSet volumes;
        Buf<ProjectileHit> hits;
        int sphere;
        readonly byte[] initialBodies;
        readonly byte[] initialWalls;
        readonly byte[] initialShots;
        byte[] bodies;
        byte[] walls;
        byte[] shots;

        public SmashSimulation(YardPhysics settings)
        {
            tuning = settings;
            World = World.Create(160);
            Walls = Destructibles.Create(3, 120);
            Shots = Projectiles.Create(4);
            volumes = VolumeSet.Create();
            hits = Buf<ProjectileHit>.Exact(4);
            try
            {
                var floor = World.Shapes.AddBox(new V3(0, -0.5f, 0), new V3(20, 0.5f, 20), Q.Identity);
                World.AddStatic(floor, Pose.Identity, Filter.Default);
                sphere = World.Shapes.AddSphere(V3.Zero, tuning.BoulderRadius);
                var crate = World.Shapes.AddBox(V3.Zero, new V3(0.48f), Q.Identity);
                for (int i = 0; i < Crates.Length; i++)
                {
                    int row = i < 3 ? 0 : i < 5 ? 1 : 2;
                    float x = 6.9f + i - (row == 0 ? 1 : row == 1 ? 3.5f : 5);
                    Crates[i] = World.AddDynamic(crate, At(new V3(x, 0.48f + row * 0.96f, 0)), tuning.CrateMass, Filter.Default);
                }
                AddTarget(-5f, false);
                AddTarget(0f, false);
                AddTarget(4f, true);
                World.UpdateBroadphase();
                initialBodies = new byte[World.SnapshotSize];
                initialWalls = new byte[Walls.SnapshotSize];
                initialShots = new byte[Shots.SnapshotSize];
                Capture(initialBodies, initialWalls, initialShots);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        static Pose At(V3 point) => new Pose(Q.Identity, point);

        void AddTarget(float x, bool glass)
        {
            var fracture = glass
                ? Fracture.Voronoi(ref World.Shapes, new V3(1.35f, 1.5f, 0.08f), Shards, (ulong)tuning.Seed, 80f)
                : Fracture.Bricks(ref World.Shapes, new V3(2, 1.5f, 0.25f), 8, 6, 1, tuning.WallMass);
            try
            {
                var desc = DestructibleDesc.Default(glass ? 180f : tuning.Threshold);
                if (!glass)
                {
                    desc.Bonded = 1;
                    desc.Anchored = 1;
                    desc.BondStrength = tuning.BondStrength;
                    desc.AnchorStrength = tuning.AnchorStrength;
                }
                Walls.Add(ref World, fracture, At(new V3(x, 1.5f, 0)), desc);
            }
            finally { fracture.Dispose(); }
        }

        public V3 Aim(V3 origin, V3 direction)
        {
            World.UpdateBroadphase();
            return World.CastRay(new RayInput(origin, origin + direction * 100f, Filter.Default), out RayHit hit)
                ? hit.Position : origin + direction * 20f;
        }

        public void Reset()
        {
            Restore(initialBodies, initialWalls, initialShots);
            Rock = -1;
            Bounces = Bursts = ArrowHits = 0;
        }

        void Capture(byte[] world, byte[] targets, byte[] projectiles)
        {
            fixed (byte* w = world, d = targets, p = projectiles)
            {
                World.Capture(w);
                Walls.Capture(d);
                Shots.Capture(p);
            }
        }

        void Restore(byte[] world, byte[] targets, byte[] projectiles)
        {
            fixed (byte* w = world, d = targets, p = projectiles)
            {
                World.Restore(w);
                Walls.Restore(d);
                Shots.Restore(p);
            }
        }

        static byte[] SnapshotBuffer(byte[] buffer, int size)
        {
            return buffer != null && buffer.Length >= size ? buffer : new byte[size];
        }

        public void Throw(YardTool tool, V3 target)
        {
            if (Rock >= 0) World.Remove(Rock);
            Rock = -1;
            Shots.Clear();
            World.UpdateBroadphase();
            bodies = SnapshotBuffer(bodies, World.SnapshotSize);
            walls = SnapshotBuffer(walls, Walls.SnapshotSize);
            shots = SnapshotBuffer(shots, Shots.SnapshotSize);
            Capture(bodies, walls, shots);
            CanReplay = true;
            LastTool = tool;
            Target = target;
            Launch();
        }

        public void Replay()
        {
            if (!CanReplay) return;
            Restore(bodies, walls, shots);
            Launch();
        }

        void Launch()
        {
            Bounces = Bursts = ArrowHits = 0;
            Rock = -1;
            var start = new V3(Target.x, 1.6f, Target.z - tuning.ThrowDistance);
            if (LastTool == YardTool.Blast)
            {
                World.Events.Clear();
                Bang(Target);
            }
            else if (LastTool == YardTool.Grenade)
            {
                Shots.Spawn(new ProjectileDesc(start, V3.Forward * tuning.GrenadeSpeed, Filter.Default)
                {
                    Radius = 0.14f, Restitution = tuning.Restitution, Bounces = 2
                });
            }
            else
            {
                bool rock = LastTool == YardTool.Boulder;
                float time = tuning.ThrowDistance / (rock ? tuning.BoulderSpeed : tuning.ArrowSpeed);
                var velocity = (Target - start) / time - World.Gravity * (0.5f * time);
                if (rock)
                {
                    Rock = World.AddDynamic(sphere, At(start), tuning.BoulderMass, Filter.Default);
                    World.MotionRef(Rock).Linear = velocity;
                }
                else Shots.Spawn(new ProjectileDesc(start, velocity, Filter.Default));
            }
        }

        void Bang(V3 point)
        {
            var blast = new Explosion
            {
                Center = point, Radius = tuning.BlastRadius, InnerRadius = 1f, Impulse = tuning.BlastImpulse,
                Up = V3.Up, UpwardBias = 0.4f, Falloff = Falloff.Linear, Filter = Filter.Default
            };
            Walls.Explode(World, blast);
            UpdateWalls();
            if (LastTool == YardTool.Blast && Walls.Breaks.Length > 0 && Walls.Breaks[0].Destructible != Glass)
                blast.Center -= V3.Forward * blast.InnerRadius;
            volumes.Explode(ref World, blast);
            Bursts++;
            Impact?.Invoke(point, blast.Impulse);
        }

        public void Step()
        {
            World.Step();
            if (Shots.Count > 0)
            {
                Shots.Step(World, World.FixedDelta, ref hits);
                for (int i = 0; i < hits.Length; i++)
                {
                    var hit = hits.Ptr[i];
                    if (LastTool == YardTool.Arrow)
                    {
                        Walls.Hit(new DestructionHit { Body = hit.Body, Point = hit.Position, Impulse = tuning.ArrowImpulse });
                        ArrowHits++;
                    }
                    else if (hit.Killed != 0)
                    {
                        Bang(hit.Position);
                        return;
                    }
                    else Bounces++;
                }
            }
            UpdateWalls();
        }

        void UpdateWalls()
        {
            Walls.Update(ref World);
            for (int i = 0; i < Walls.Breaks.Length; i++)
            {
                var broken = Walls.Breaks.Ptr[i];
                Impact?.Invoke(broken.Point, broken.Impulse);
            }
        }

        public void Dispose()
        {
            hits.Dispose();
            volumes.Dispose();
            Shots.Dispose();
            Walls.Dispose();
            World.Dispose();
        }
    }
}
