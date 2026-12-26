using Frent.Native;
using Frent.Native.UnityBridge;
using Unity.Burst;

namespace Game
{
    public struct Position { public float X; }
    public struct Velocity { public float X; }

    /// <summary>1 when managed code ran it, 2 when Burst's did.</summary>
    public struct RanAs { public int Value; }

    public static class Who
    {
        public static int Runs() { int by = 2; Managed(ref by); return by; }
        [BurstDiscard] static void Managed(ref int by) => by = 1;
    }

    public partial struct Move : IJobEntity
    {
        public float Seconds;
        void Execute(ref Position position, in Velocity velocity, ref RanAs ran)
        {
            position.X += velocity.X * Seconds;
            ran.Value = Who.Runs();
        }
    }

    [BurstCompile]
    public static class Frame
    {
        [BurstCompile]
        public static int Update(ref NativeWorld world, float seconds)
        {
            new Move { Seconds = seconds }.ScheduleParallel(world).Complete();
            return Who.Runs();
        }
    }
}
