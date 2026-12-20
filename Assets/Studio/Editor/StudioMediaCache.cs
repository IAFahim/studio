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
                            File.Move(temp, path, true);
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

        internal void Forget(string url)
        {
            var path = Path.Combine(folder, Hash128.Compute(url).ToString());
            try { File.Delete(path); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        static bool IsImage(byte[] data)
        {
            if (data == null || data.Length < 24 || data.Length > Limit) return false;
            if (data[0] == 137 && data[1] == 80 && data[2] == 78 && data[3] == 71)
                return data.Length >= 45 && Int32(data, 4) == 0x0d0a1a0a && Int32(data, 8) == 13 &&
                       Int32(data, 12) == 0x49484452 && Int32(data, data.Length - 8) == 0x49454e44 &&
                       Fits(Int32(data, 16), Int32(data, 20));

            if (data[0] != 0xff || data[1] != 0xd8 || data[data.Length - 2] != 0xff || data[data.Length - 1] != 0xd9)
                return false;
            for (var offset = 2; offset + 4 < data.Length;)
            {
                if (data[offset++] != 0xff) return false;
                while (offset < data.Length && data[offset] == 0xff) offset++;
                if (offset + 3 >= data.Length) return false;
                var marker = data[offset++];
                var size = UInt16(data, offset);
                if (size < 2 || size > data.Length - offset) return false;
                if (marker == 0xc0 || marker == 0xc1 || marker == 0xc2)
                    return size >= 11 && Fits(UInt16(data, offset + 5), UInt16(data, offset + 3));
                if (marker == 0xda || marker == 0xd9) return false;
                offset += size;
            }
            return false;
        }

        static int UInt16(byte[] bytes, int index) => bytes[index] << 8 | bytes[index + 1];
        static int Int32(byte[] bytes, int index) => UInt16(bytes, index) << 16 | UInt16(bytes, index + 2);
        static bool Fits(int w, int h) => w > 0 && h > 0 && w <= 4096 && h <= 4096 && w * h <= 4096 * 2160;
    }
}
