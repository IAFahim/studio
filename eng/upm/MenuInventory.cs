using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Timeline;

namespace Studio.TimelineSurface.Tests
{
    internal static class MenuInventory
    {
        public static object Edit(TlClip asset, string field)
        {
            using var inspector = new SerializedObject(asset);
            var value = inspector.FindProperty("Data." + field);
            Assert.IsNotNull(value, field);
            if (asset.Data.ClipType.FullName == "SA.Tl.TimelineFootIKClip")
                Assert.AreEqual(1f, value.floatValue, "New Foot IK Weight");
            object expected;
            switch (value.propertyType)
            {
                case SerializedPropertyType.Float:
                    expected = value.floatValue = 0.75f;
                    break;
                case SerializedPropertyType.Boolean:
                    expected = value.boolValue = !value.boolValue;
                    break;
                case SerializedPropertyType.Enum:
                    value.enumValueIndex = 1;
                    expected = value.enumNames[1];
                    break;
                default:
                    Assert.AreEqual(SerializedPropertyType.Integer, value.propertyType);
                    expected = value.intValue = 3;
                    break;
            }
            Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
            return expected;
        }

        public static void Check(string[][] rows)
        {
            var expected = rows.Select(row => (operation: row[0], menu: row[1], marker: false)).ToList();
#if HAS_INVENTORY
            expected.Add(("Tl.Pack.Inventory.PickupMarker", "PickupMarker", true));
#endif
            var names = expected.Select(item => item.operation).ToArray();
            CollectionAssert.AllItemsAreUnique(names);
            CollectionAssert.AllItemsAreUnique(expected.Select(item => item.menu).ToArray());
#if STUDIO_COMPILATION_PROJECTS
            var assemblies = CompilationPipeline.GetProjects(ProjectTarget.Editor)
                .Select(project => (project.name, sources: project.sourceFileRelativePaths));
#else
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Editor)
                .Select(assembly => (assembly.name, sources: assembly.sourceFiles));
#endif
            var fixtures = assemblies
                .Where(assembly => assembly.sources.Any(path => path.Replace('\\', '/').Contains("/Tests/")))
                .Select(assembly => assembly.name).Concat(TestOnly()).ToHashSet(StringComparer.Ordinal);
            var declared = Declarations(fixtures).ToArray();
            CollectionAssert.AreEquivalent(names, declared.Select(type => type.FullName).ToArray(), "Clip and marker declarations");

            var mirrors = TypeCache.GetTypesDerivedFrom<TlClipData>()
                .Where(type => !type.IsAbstract && type.Namespace == "Tl.Generated" && !fixtures.Contains(type.Assembly.GetName().Name))
                .Select(type => (TlClipData)Activator.CreateInstance(type)).ToArray();
            CollectionAssert.AreEquivalent(declared, mirrors.Select(data => data.ClipType).ToArray(), "Generated clip and marker data");

            var entries = TypeCache.GetTypesDerivedFrom<TlMenuTrack>()
                .Concat(TypeCache.GetTypesDerivedFrom<TlMenuMarker>())
                .Where(type => !type.IsAbstract && !fixtures.Contains(type.Assembly.GetName().Name)).ToArray();
            var stubs = expected.Select(item => Stub(item.operation, item.marker)).ToArray();
            CollectionAssert.AreEquivalent(stubs, entries.Select(type => type.Name).ToArray(), "Compiled Timeline entries");
            var folder = TlMenuStubFiles.Folder + "/TlMenus";
            CollectionAssert.AreEquivalent(stubs.Select(name => name + ".cs").ToArray(),
                Directory.GetFiles(folder, "*.cs").Select(path => Path.GetFileName(path)).ToArray(), "Timeline menu sources");

            foreach (var item in expected)
            {
                var operation = declared.Single(type => type.FullName == item.operation);
                var label = item.marker ? operation.Name :
                    ((Tl.TlClipAttribute)Attribute.GetCustomAttribute(operation, typeof(Tl.TlClipAttribute))).Menu;
                Assert.AreEqual(item.menu, label, item.operation);
                var mirror = mirrors.Single(data => data.ClipType == operation);
                Assert.AreEqual(operation.Assembly, mirror.GetType().Assembly, item.operation);
                var stem = item.operation.Replace('.', '_');
                Assert.AreEqual(stem + (item.marker ? "_TlMarkerData" : "_TlData"), mirror.GetType().Name);
                Assert.AreEqual(item.marker, mirror is TlMarkerData, item.operation);
                Assert.AreEqual(item.menu, mirror.MenuName, item.operation);
                var stub = Stub(item.operation, item.marker);
                var entry = entries.Single(type => type.Name == stub);
                Assert.AreEqual("Tl.Generated." + stub, entry.FullName);
                Assert.AreEqual("Tl.Generated.Menus.Editor", entry.Assembly.GetName().Name);
                Assert.IsTrue(entry.IsPublic && !entry.ContainsGenericParameters, stub);
                Assert.IsFalse(entry.IsDefined(typeof(HideInMenuAttribute), false), stub);
                var display = (DisplayNameAttribute)Attribute.GetCustomAttribute(entry, typeof(DisplayNameAttribute));
                Assert.IsNotNull(display, stub);
                Assert.AreEqual(item.menu, display.DisplayName, stub);
                var path = folder + "/" + stub + ".cs";
                Assert.IsTrue(File.Exists(path), path);
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                Assert.IsNotNull(script, path);
                Assert.AreEqual(entry, script.GetClass(), path);
                var dataName = mirror.GetType().FullName + ", " + operation.Assembly.GetName().Name;
                var source = item.marker ? TlMenuStubFiles.MarkerText(stub, item.menu, dataName) :
                    TlMenuStubFiles.Text(stub, item.menu, dataName);
                Assert.AreEqual(source, File.ReadAllText(path).Replace("\r\n", "\n"), path);
                var instance = ScriptableObject.CreateInstance(entry);
                try
                {
                    TlClipData template = item.marker
                        ? ((TlMenuMarker)instance).CreateTemplate()
                        : ((TlMenuTrack)instance).CreateTemplate();
                    Assert.AreEqual(mirror.GetType(), template.GetType(), stub);
                    Assert.AreEqual(operation, template.ClipType, stub);
                    Assert.AreEqual(item.menu, template.MenuName, stub);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
        }

        [Serializable]
        sealed class Definition
        {
            public string name = "";
            public string[] defineConstraints = Array.Empty<string>();
        }

        static IEnumerable<string> TestOnly()
            => AssetDatabase.FindAssets("t:AssemblyDefinitionAsset")
                .Select(guid => AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(AssetDatabase.GUIDToAssetPath(guid)))
                .Select(asset => JsonUtility.FromJson<Definition>(asset.text))
                .Where(definition => definition.defineConstraints.Contains("UNITY_INCLUDE_TESTS"))
                .Select(definition => definition.name);

        static string Stub(string operation, bool marker)
            => operation.Replace('.', '_') + (marker ? "_TlMarkerMenu" : "_TlMenu");

        static IEnumerable<Type> Declarations(HashSet<string> fixtures)
        {
            var core = typeof(Tl.TlClipAttribute).Assembly.GetName().Name;
            var markers = new HashSet<Type>();
            foreach (var assembly in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies())
            {
                if (assembly.IsDynamic || !assembly.GetReferencedAssemblies().Any(reference => reference.Name == core) ||
                    fixtures.Contains(assembly.GetName().Name))
                    continue;
                foreach (var type in assembly.GetTypes().Where(candidate => candidate.IsValueType))
                {
                    if (type.IsDefined(typeof(Tl.TlClipAttribute), false))
                        yield return type;
                    foreach (var face in type.GetInterfaces())
                    {
                        if (!face.IsGenericType || face.GetGenericTypeDefinition() != typeof(Tl.IMarker<>))
                            continue;
                        var marker = face.GetGenericArguments()[0];
                        if (marker.Assembly == assembly && marker.IsValueType)
                            markers.Add(marker);
                    }
                }
            }
            foreach (var marker in markers)
                yield return marker;
        }
    }
}
