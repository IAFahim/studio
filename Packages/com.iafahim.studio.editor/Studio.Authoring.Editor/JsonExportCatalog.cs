using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEditor;

[assembly: InternalsVisibleTo("Studio.Authoring.Editor.Tests")]

namespace Studio.Authoring
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class JsonExportCatalog
    {
        static readonly Lazy<JsonExportCatalog> Cache = new(Discover);
        public static JsonExportCatalog Shared => Cache.Value;

        readonly Dictionary<string, IJsonExport> byId = new(StringComparer.Ordinal);
        public IReadOnlyList<IJsonExport> Exporters { get; }
        public IReadOnlyList<string> Issues { get; }

        static JsonExportCatalog Discover()
        {
            var exporters = new List<IJsonExport>();
            var issues = new List<string>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<IJsonExport>())
            {
                if (!type.IsClass || type.IsAbstract || !type.IsVisible || type.ContainsGenericParameters)
                    continue;
                if (!type.IsSealed || type.GetConstructor(Type.EmptyTypes) == null)
                {
                    issues.Add($"Declare {type.FullName} as a sealed class with a public parameterless constructor.");
                    continue;
                }
                try
                {
                    exporters.Add((IJsonExport)Activator.CreateInstance(type));
                }
                catch (Exception error)
                {
                    issues.Add($"Cannot create {type.FullName}. {error.GetBaseException().Message}");
                }
            }
            return new JsonExportCatalog(exporters, issues);
        }

        internal JsonExportCatalog(IEnumerable<IJsonExport> exporters, List<string> issues = null)
        {
            issues ??= new List<string>();
            var seen = new Dictionary<string, Type>(StringComparer.Ordinal);
            foreach (var exporter in exporters.OrderBy(item => item.GetType().FullName, StringComparer.Ordinal))
            {
                var type = exporter.GetType();
                try
                {
                    string id = exporter.Id;
                    if (string.IsNullOrEmpty(id) || !Regex.IsMatch(id, @"\A[a-z0-9-]+(?:\.[a-z0-9-]+)*\z"))
                    {
                        issues.Add($"{type.FullName} needs a lowercase package ID. Use letters a-z, digits and hyphens separated by single dots.");
                        continue;
                    }
                    if (!seen.TryAdd(id, type))
                    {
                        byId.Remove(id);
                        issues.Add($"Duplicate ID '{id}' in {seen[id].FullName} and {type.FullName}. Give each exporter a unique ID.");
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(exporter.DisplayName))
                        issues.Add($"{type.FullName} needs a display name.");
                    else
                        byId.Add(id, exporter);
                }
                catch (Exception error)
                {
                    issues.Add($"Cannot read {type.FullName}. {error.Message}");
                }
            }
            Exporters = Array.AsReadOnly(byId.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value).ToArray());
            Issues = issues.AsReadOnly();
        }

        public bool TryGet(string id, out IJsonExport exporter)
        {
            exporter = null;
            return id != null && byId.TryGetValue(id, out exporter);
        }

        public string Export(string id, string parentDirectory)
        {
            if (!TryGet(id, out var exporter))
                throw new ArgumentException($"No unique JSON exporter is registered for '{id}'.", nameof(id));
            return JsonPublisher.Publish(exporter, id, parentDirectory);
        }
    }
}
