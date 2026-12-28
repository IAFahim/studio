using Inp;
using Inp.UnityHost;
using NUnit.Framework;
using Unity.Entities;
using UnityEngine;

public sealed class ButtonTests
{
    [Test]
    public void Inp()
    {
        Assert.IsTrue(Application.isPlaying);
        using var world = new Unity.Entities.World("Player");
        var program = ScriptableObject.CreateInstance<InputProgram>();
        try
        {
            program.Routes = new[]
            {
                new RouteBinding { Route = 0, Seat = 0, Generation = 1, Target = 50, TargetGeneration = 3 }
            };
            program.Checks = new[]
            {
                new InputCheck
                {
                    Rule = new Rule { Route = -1, Fire = Fire.EachMatch, Id = 11, Outcome = Outcome.Play, Argument = 13 },
                    Sequence = new[] { Step.Press(0) }
                }
            };
            var manager = world.EntityManager;
            var entity = program.Create(manager);
            var edge = new InputEvent { Generation = 1, Value = Sample.Button(0, true) };
            Assert.IsTrue(InputSimulation.Enqueue(manager, entity, 0, edge));
            var simulation = world.GetExistingSystem<InputSimulationSystem>();
            simulation.Update(world.Unmanaged);
            var signals = manager.GetBuffer<InputSignal>(entity);
            Assert.AreEqual(1, signals.Length);
            Assert.AreEqual(50u, signals[0].Value.Target);
            Assert.AreEqual(13, signals[0].Value.Argument);
            simulation.Update(world.Unmanaged);
            Assert.AreEqual(0, manager.GetBuffer<InputSignal>(entity).Length);
        }
        finally
        {
            Object.Destroy(program);
        }
    }
}
