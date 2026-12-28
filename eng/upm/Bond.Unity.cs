using System.Collections;
using Bond.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class BattleTests
{
    static unsafe int EnemyHealth(BondLockstepController controller) => controller.RuntimePtr->Units[1].Health;

    [UnityTest]
    public IEnumerator Fireball()
    {
        var actor = new GameObject("Arena");
        try
        {
            var controller = actor.AddComponent<BondLockstepController>();
            controller.AutoStepInPlayMode = false;
            controller.UseEcsSimulation = false;
            controller.InitializeIfNeeded();
            yield return null;
            Assert.IsTrue(controller.IsRuntimeReady);
            controller.StepFrames(20);
            int before = EnemyHealth(controller);
            Assert.IsTrue(controller.TriggerPreset("fireball_barrage"));
            controller.StepFrames(2);
            Assert.Less(EnemyHealth(controller), before);
        }
        finally
        {
            Object.Destroy(actor);
        }
    }
}
