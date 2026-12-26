using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Studio.Authoring.Tests
{
    public sealed class UnityDiscoveryTests
    {
        [Test]
        public void TypeCacheFindsTheTestWriterAndSharedCatalogRegistersOnlyPublicAdapters()
        {
            var types = TypeCache.GetTypesDerivedFrom<IJsonExport>();
            Assert.That(types, Does.Contain(typeof(JsonExportCatalogTests.Writer)));

            var catalog = JsonExportCatalog.Shared;
            Assert.That(JsonExportCatalog.Shared, Is.SameAs(catalog));
            var adapters = types.Where(type => type.IsVisible && type.IsClass && type.IsSealed &&
                !type.ContainsGenericParameters && type.GetConstructor(Type.EmptyTypes) != null);
            Assert.That(catalog.Exporters.Select(item => item.GetType()), Is.EquivalentTo(adapters),
                string.Join(Environment.NewLine, catalog.Issues));
            foreach (var adapter in catalog.Exporters)
            {
                Assert.That(catalog.TryGet(adapter.Id, out var registered), Is.True);
                Assert.That(registered, Is.SameAs(adapter));
            }
        }
    }
}
