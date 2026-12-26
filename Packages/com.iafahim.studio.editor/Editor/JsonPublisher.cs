using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;

namespace Studio.Authoring
{
    internal static class JsonPublisher
    {
        internal static string Publish(IJsonExport exporter, string id, string parent)
        {
            if (string.IsNullOrEmpty(parent)) return null;
            if (!Path.IsPathFullyQualified(parent) || !Directory.Exists(parent))
                throw new DirectoryNotFoundException("Choose an existing parent folder with an absolute path.");
            if (exporter.Id != id || !exporter.CanExport)
                throw new InvalidOperationException($"Select compatible content for {id} and try again.");

            string destination = Path.Combine(parent, id);
            if (Directory.Exists(destination) || File.Exists(destination))
                throw new IOException($"'{destination}' already exists. Choose another parent folder.");

            string stage = Path.Combine(parent, ".studio-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                exporter.Write(stage);
                if (!Validate(new DirectoryInfo(stage)))
                    throw new InvalidDataException($"{id} must write at least one UTF-8 .json file.");
                Directory.Move(stage, destination);
                return destination;
            }
            catch
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
                throw;
            }
        }

        static bool Validate(DirectoryInfo folder)
        {
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"The export folder '{folder.Name}' must be a real directory.");
            bool found = false;
            foreach (var entry in folder.EnumerateFileSystemInfos())
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException($"Remove the link '{entry.Name}' from the export.");
                if (entry is DirectoryInfo child)
                {
                    found |= Validate(child);
                    continue;
                }
                if (!entry.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    ReadOnlySpan<byte> contents = File.ReadAllBytes(entry.FullName);
                    if (contents.StartsWith(Encoding.UTF8.Preamble))
                        contents = contents[Encoding.UTF8.Preamble.Length..];
                    if (!Utf8.IsValid(contents))
                        throw new InvalidDataException($"Save '{entry.Name}' as UTF-8 before exporting.");
                    var reader = new Utf8JsonReader(contents);
                    if (!reader.Read()) throw new JsonException("Expected a JSON value.");
                    while (reader.Read()) { }
                    found = true;
                }
                catch (JsonException error)
                {
                    throw new InvalidDataException($"'{entry.Name}' must contain valid UTF-8 JSON. {error.Message}", error);
                }
            }
            return found;
        }
    }
}
