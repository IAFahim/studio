using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Studio.Editor
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StudioMediaCache
    {
        const int Limit = 8 * 1024 * 1024;
        static readonly HttpClient Client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = Limit
        };

        public static readonly StudioMediaCache Shared = new StudioMediaCache("Library/Studio/Previews", Download);
        readonly string folder;
        readonly Func<Uri, CancellationToken, Task<byte[]>> download;

        public StudioMediaCache(string folder, Func<Uri, CancellationToken, Task<byte[]>> download)
        {
            this.folder = Path.GetFullPath(folder);
            this.download = download;
        }

        static async Task<byte[]> Download(Uri uri, CancellationToken token)
        {
            using var response = await Client.GetAsync(uri, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }

        static bool IsRelease(string value, out Uri uri)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Scheme != "https" ||
                uri.Host != "github.com" || uri.UserInfo != "" || !uri.IsDefaultPort) return false;
            var parts = uri.Segments;
            return parts.Length == 7 && parts[3] == "releases/" && parts[4] == "download/";
        }

        public Task<byte[]> Read(string url, CancellationToken token)
        {
            if (!IsRelease(url, out var uri)) return Task.FromResult<byte[]>(null);
            var path = Path.Combine(folder, Hash128.Compute(url).ToString());
            return Task.Run(async () =>
            {
                try
                {
                    if (File.Exists(path) && new FileInfo(path).Length <= Limit)
                    {
                        var cached = File.ReadAllBytes(path);
                        if (IsImage(cached)) return cached;
                    }
                    token.ThrowIfCancellationRequested();
                    var data = await download(uri, token).ConfigureAwait(false);
                    if (!IsImage(data)) return null;
                    try
                    {
                        Directory.CreateDirectory(folder);
                        var temp = path + "." + Guid.NewGuid().ToString("N");
                        try
                        {
                            File.WriteAllBytes(temp, data);
                            if (File.Exists(path)) File.Delete(path);
                            File.Move(temp, path);
                        }
                        finally { File.Delete(temp); }
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                    return data;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                    e is HttpRequestException || e is OperationCanceledException) { return null; }
            });
        }

        static bool IsImage(byte[] data) => data != null && data.Length >= 24 && data.Length <= Limit &&
            (data[0] == 0xff && data[1] == 0xd8 && data[data.Length - 2] == 0xff && data[data.Length - 1] == 0xd9 ||
             data[0] == 137 && data[1] == 80 && data[2] == 78 && data[3] == 71);
    }
}
