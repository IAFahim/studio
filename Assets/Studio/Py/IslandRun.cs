using System;
using Py;
using Py.Character;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class IslandCourse
    {
        public float BeachEnd = 3, CliffEdge = 7;
        public float BayRock = 19, BayEnd = 22, Shore = 32, Takeoff = 39;
        public float Landing = 50, Stripes = 52, Ledge = 60, Pad = 66;
        public float VineHeight = 6, SeaLevel = 0, RockHeight = 1, WallHeight = 3;
        public float MoonRadius = 4, Pull = 30, LaunchSpeed = 24;
        public float Speed = 9, ClimbSpeed = 6, SwimSpeed = 6, GlideSpeed = 11;
        public float HookX = 44, HookHeight = 7, RopeReach = 9;
        public float WallJumpOut = 0.6f, WallCooldown = 0.6f, PullUpSpeed = 7;
        public float SwimJumpSpeed = 12, SwimJumpDepth = 2.5f;
        public float RescueHeight = -6;
        public PlatformerAbilities Moves = PlatformerAbilities.Climb | PlatformerAbilities.Glide |
            PlatformerAbilities.Swim | PlatformerAbilities.Rope | PlatformerAbilities.WallRun |
            PlatformerAbilities.LedgeGrab | PlatformerAbilities.JumpPad;
        public V3 Moon => new V3(Pad, WallHeight + MoonRadius + 9, 0);
        public V3 Hook => new V3(HookX, RockHeight + HookHeight, 0);
        public V3 Flag => Moon + V3.Up * MoonRadius;

        public string Problem()
        {
            if (!(Finite(BeachEnd) && Finite(CliffEdge) && Finite(BayRock) && Finite(BayEnd) && Finite(Shore) &&
                Finite(Takeoff) && Finite(Landing) && Finite(Stripes) && Finite(Ledge) && Finite(Pad) &&
                Finite(VineHeight) && Finite(SeaLevel) && Finite(RockHeight) && Finite(WallHeight) &&
                Finite(MoonRadius) && Finite(Pull) && Finite(LaunchSpeed) &&
                Finite(Speed) && Finite(ClimbSpeed) && Finite(SwimSpeed) && Finite(GlideSpeed) &&
                Finite(HookX) && Finite(HookHeight) && Finite(RopeReach) &&
                Finite(WallJumpOut) && Finite(WallCooldown) && Finite(PullUpSpeed) &&
                Finite(SwimJumpSpeed) && Finite(SwimJumpDepth) && Finite(RescueHeight)))
                return "Use finite values for all island course settings.";
            if (!(BeachEnd > 1 && CliffEdge > BeachEnd && BayRock > CliffEdge && BayEnd > BayRock && Shore > BayEnd))
                return "Place the beach, cliff, bay rock, bay end and shore in order from left to right.";
            if (!(Takeoff > Shore + 2 && HookX > Takeoff && Landing > HookX &&
                Stripes > Landing && Ledge > Stripes && Pad > Ledge + 3))
                return "Place the takeoff, hook, landing, stripes, ledge and pad in order. Leave three metres after the ledge for the flag.";
            if (SeaLevel <= -2 || SeaLevel >= RockHeight || RescueHeight >= -3)
                return "Keep the water above -2 m and below the rocks. Put the rescue height below the lagoon floor at -3 m.";
            if (MoonRadius <= 0 || Pull <= 0 || LaunchSpeed <= 0 || RopeReach <= 0)
                return "Use positive values for moon radius, gravity, launch speed and rope reach.";
            return null;
        }

        static bool Finite(float value) => value >= -float.MaxValue && value <= float.MaxValue;
    }

    public sealed unsafe class IslandRun : IDisposable
    {
        public const float Delta = 1f / 60;
        readonly IslandCourse course;
        World world;
        CharacterSystem characters;
        CharacterContext context;
        PlatformerSystem moves;
        VolumeSet volumes;
        Buf<JumpPad> pads;
        Buf<V3> ropes;

        public V3 Feet => disposed ? throw new ObjectDisposedException(nameof(IslandRun)) : characters.States.Ptr[0].Pose.pos;
        public bool Grounded => !disposed && characters.States.Ptr[0].IsGrounded;
        public PlatformerState State => disposed ? throw new ObjectDisposedException(nameof(IslandRun)) : moves.States.Ptr[0];
        public PlatformerMode Mode => State.Mode;
        public ulong Digest => disposed ? 0 : world.Digest() ^ moves.Digest();
        public int Ticks { get; private set; }
        public int Checkpoint { get; private set; }
        public int Resets { get; private set; }
        int savedMoves;
        bool disposed;
        public bool NeedsRescue => Feet.y < course.RescueHeight || Feet.x < -6 ||
            (Feet.x > course.BayEnd - 1 && !Used(PlatformerMode.Glide)) ||
            (Feet.x > course.Shore && !Used(PlatformerMode.Swim)) ||
            (Feet.x > course.Landing - 1 && !Used(PlatformerMode.Rope)) ||
            (Feet.x > course.Ledge && (!Used(PlatformerMode.WallRun) || !Kicked || !Used(PlatformerMode.LedgeHang)));
        public bool Kicked { get; private set; }
        public bool ClockStarted { get; private set; }
        public V3 Spawn => Checkpoint == 2 ? new V3(course.Ledge + 2, course.WallHeight + 0.01f, 0) :
            Checkpoint == 1 ? new V3(course.Shore + 2, course.RockHeight + 0.01f, 0) : new V3(0, 0.01f, 0);
        public bool Landed { get; private set; }
        public bool Finished { get; private set; }
        public int Seen { get; private set; }
        public bool Used(PlatformerMode mode) => (Seen & (1 << (int)mode)) != 0;
        public bool Launched { get; private set; }

        public IslandRun(IslandCourse settings)
        {
            course = settings ?? throw new ArgumentNullException(nameof(settings));
            if (course.Problem() is string error) throw new ArgumentException(error, nameof(settings));
            Create();
        }

        void Create()
        {
            disposed = false;
            world = World.Create(32);
            characters = CharacterSystem.Create(1);
            context = CharacterContext.Create();
            moves = PlatformerSystem.Create(1);
            volumes = VolumeSet.Create();
            pads = new Buf<JumpPad>(1);
            ropes = new Buf<V3>(1);
            world.FixedDelta = Delta;
            moves.Base.GravityVector = -V3.Up * course.Pull;
            moves.Params.Abilities = course.Moves;
            moves.Params.ClimbTag = 1;
            moves.Params.GroundMaxSpeed = course.Speed;
            moves.Params.AirMaxSpeed = course.Speed;
            moves.Params.GlideSpeed = course.GlideSpeed;
            moves.Params.ClimbSpeed = course.ClimbSpeed;
            moves.Params.SwimMaxSpeed = course.SwimSpeed;
            moves.Params.RopeRange = course.RopeReach;
            moves.Params.HeldJumpAcceleration = 0;
            moves.Params.WallJumpOut = course.WallJumpOut;
            moves.Params.WallCooldown = course.WallCooldown;
            moves.Params.LedgeClimbSpeed = course.PullUpSpeed;
            moves.Params.SwimJumpSpeed = course.SwimJumpSpeed;
            moves.Params.SwimSharpness = 20;
            moves.Params.SwimJumpDepth = course.SwimJumpDepth;
            Build();
        }

        void Box(float left, float right, float top, float back = -2, byte tags = 0)
        {
            var paint = Material.Default;
            paint.CustomTags = tags;
            var center = new V3((left + right) / 2, top - 5, back + 2);
            int shape = world.Shapes.AddBox(V3.Zero, new V3((right - left) / 2, 5, 2), Q.Identity);
            world.AddStatic(shape, new Pose(Q.Identity, center), Filter.Default, world.AddMaterial(paint));
        }

        void Build()
        {
            Box(-6, course.BeachEnd, 0);
            Box(course.BeachEnd, course.CliffEdge, course.VineHeight, -2, 1);
            Box(course.BayRock, course.BayEnd, 2);
            Box(course.BayEnd, course.Shore, -3);
            volumes.Water.Add(new WaterVolume
            {
                Region = new Aabb(new V3(course.BayEnd, -5, -2), new V3(course.Shore, course.SeaLevel, 2)),
                Up = V3.Up, Surface = course.SeaLevel, Density = 1000, Filter = Filter.Default
            });
            Box(course.Shore, course.Takeoff, course.RockHeight);
            ropes.Add(course.Hook);
            Box(course.Landing, course.Stripes + 1, course.RockHeight);
            Box(course.Stripes, course.Ledge, 6, 0.55f);
            Box(course.Ledge, course.Pad + 3, course.WallHeight);
            pads.Add(new JumpPad
            {
                Region = new Aabb(new V3(course.Pad - 1, course.WallHeight - 0.1f, -2), new V3(course.Pad + 1, course.WallHeight + 0.2f, 2)),
                Velocity = V3.Up * course.LaunchSpeed
            });
            var sphere = world.Shapes.AddSphere(V3.Zero, course.MoonRadius);
            world.AddStatic(sphere, new Pose(Q.Identity, course.Moon), Filter.Default);
            volumes.Gravity.Add(new GravityZone
            {
                Kind = GravityKind.Point, Center = course.Moon, Radius = course.MoonRadius * 2.5f,
                Strength = course.Pull, Falloff = Falloff.Constant, Filter = Filter.Default
            });
            int capsule = world.Shapes.AddCapsule(V3.Up * 0.5f, V3.Up * 1.5f, 0.5f);
            characters.Add(ref world, capsule, new Pose(Q.Identity, Spawn), Filter.Default, CharacterProperties.Default);
            moves.Add(V3.Up);
            world.UpdateBroadphase();
        }

        public void ReturnToFlag()
        {
            if (disposed) throw new ObjectDisposedException(nameof(IslandRun));
            Dispose();
            Create();
            Seen = savedMoves;
            Launched = Landed = false;
            Kicked = Checkpoint == 2;
            Resets++;
        }

        public void TourStep()
        {
            int tick = Ticks;
            bool jump = tick >= 110 && tick < 195 || tick == 300 || tick == 360 || tick == 404 || tick == 470;
            Step(1, jump, tick == 388);
        }

        public void Step(float right, bool jump, bool catchRope)
        {
            if (disposed) throw new ObjectDisposedException(nameof(IslandRun));
            if (Finished) return;
            ClockStarted |= right != 0 || jump || catchRope;
            if (!ClockStarted) return;
            var up = State.Up;
            var previous = Mode;
            moves.Inputs.Ptr[0] = new PlatformerInput
            {
                Move = new V3(up.y, -up.x, 0) * right,
                Buttons = (jump ? PlatformerButtons.Jump : 0) | (catchRope ? PlatformerButtons.Interact : 0)
            };
            moves.Tick(ref world, ref characters, ref context, PlatformerEnv.From(volumes, pads, ropes), Delta);
            world.Step();
            Ticks++;
            if (previous == PlatformerMode.WallRun && Mode == PlatformerMode.Air && jump && characters.States.Ptr[0].RelativeVelocity.y > 0)
                Kicked = true;
            Seen |= 1 << (int)Mode;
            if (Math.Abs(Feet.x - course.Pad) <= 1 && Feet.y < course.WallHeight + 1 &&
                characters.States.Ptr[0].RelativeVelocity.y > course.LaunchSpeed / 2)
                Launched = true;
            if (NeedsRescue)
            {
                ReturnToFlag();
                return;
            }
            if (Grounded)
            {
                if ((Feet.x > course.Shore + 1 && Feet.x < course.Takeoff && Checkpoint < 1) ||
                    (Feet.x > course.Ledge + 1 && Feet.x < course.Pad - 1 && Checkpoint < 2))
                {
                    Checkpoint = Feet.x < course.Takeoff ? 1 : 2;
                    savedMoves = Seen;
                }
                if (Launched && M.Length(Feet - course.Moon) < course.MoonRadius + 0.3f)
                {
                    Landed = true;
                    Finished = M.Length(Feet - course.Flag) < 0.65f;
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ropes.Dispose();
            pads.Dispose();
            volumes.Dispose();
            moves.Dispose();
            context.Dispose();
            characters.Dispose();
            world.Dispose();
        }
    }
}