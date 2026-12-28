using NUnit.Framework;
using Py;
using UnityEngine;

public sealed class BodyTests
{
    [Test]
    public unsafe void Py()
    {
        Assert.IsTrue(Application.isPlaying);
        var world = World.Create(64);
        try
        {
            var sphere = world.Shapes.AddSphere(V3.Zero, 0.5f);
            var pose = new global::Py.Pose(Q.Identity, new V3(0, 2, 0));
            var id = world.AddDynamic(sphere, pose, 1f, Filter.Default);
            world.UpdateBroadphase();
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            try
            {
                ball.transform.position = Vector3.up * 2f;
                for (int tick = 0; tick < 30; tick++)
                    world.Step();
                var position = world.Bodies.Ptr[id].Pose.pos;
                ball.transform.position = new Vector3(position.x, position.y, position.z);
                Assert.Less(ball.transform.position.y, 2f);
            }
            finally
            {
                Object.Destroy(ball);
            }
        }
        finally
        {
            world.Dispose();
        }
    }
}
