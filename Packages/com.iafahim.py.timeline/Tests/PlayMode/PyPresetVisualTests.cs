#if PY_TIMELINE_GRAPHICS
using NUnit.Framework;
using Unity.Entities;
using Unity.Rendering;
using EcsWorld = global::Unity.Entities.World;

namespace Py.Timeline
{
    public sealed class PyPresetVisualTests
    {
        [Test]
        public void ShapeSelectsAllPartsAndFallsBackForAnEmptyOrRemovedSlot()
        {
            using var ecs = new EcsWorld("Py Timeline artwork");
            var entities = ecs.EntityManager;
            var system = ecs.CreateSystem<PyPresetVisualSystem>();
            var actor = entities.CreateEntity(typeof(PyTimelineBinding));
            var original = entities.CreateEntity(typeof(MaterialMeshInfo));
            var hat = entities.CreateEntity(typeof(MaterialMeshInfo));
            var coat = entities.CreateEntity(typeof(MaterialMeshInfo));
            var other = entities.CreateEntity(typeof(MaterialMeshInfo));
            var links = entities.AddBuffer<PyPresetRenderer>(actor);
            links.Add(new PyPresetRenderer { Slot = 0, Target = original });
            links.Add(new PyPresetRenderer { Slot = 2, Target = hat });
            links.Add(new PyPresetRenderer { Slot = 2, Target = coat });

            void Step(int index, bool first)
            {
                entities.SetComponentData(actor, new PyTimelineBinding { ActiveShape = index });
                system.Update(ecs.Unmanaged);
                entities.CompleteAllTrackedJobs();
                Assert.AreEqual(first, entities.IsComponentEnabled<MaterialMeshInfo>(original));
                Assert.IsTrue(entities.IsComponentEnabled<MaterialMeshInfo>(other));
                if (entities.Exists(hat)) Assert.AreEqual(!first, entities.IsComponentEnabled<MaterialMeshInfo>(hat));
                if (entities.Exists(coat)) Assert.AreEqual(!first, entities.IsComponentEnabled<MaterialMeshInfo>(coat));
            }

            Step(0, true);
            Step(2, false);
            Step(1, true);
            Step(2, false);
            entities.DestroyEntity(hat);
            Step(2, false);
            entities.DestroyEntity(coat);
            var replacement = entities.CreateEntity(typeof(MaterialMeshInfo));
            Step(2, true);
            Assert.IsTrue(entities.IsComponentEnabled<MaterialMeshInfo>(replacement));
        }
    }
}
#endif
