using Gi;
using NUnit.Framework;

public sealed class FieldTests
{
    [Test]
    public void Gi()
    {
        var world = World.New();
        try
        {
            var grid = Grid.New(world, 8, 0f, 0f, 256f);
            var threat = Layer.New(world);
            var stamp = Stamp.Disk(world, 4, 10);
            World.Place(world, threat, 32.5f, 64.5f, stamp, gain: 1);
            World.Process(world);
            Assert.Greater(World.Query(world, grid, threat, 32, 64), 0);
            Assert.AreEqual(0, World.Query(world, grid, threat, 128, 64));
        }
        finally
        {
            World.Free(world);
        }
    }
}
