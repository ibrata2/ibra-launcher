// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace AmericasLauncher.Services;

/// <summary>Installs a separate Windows application, never a game runner.</summary>
internal static class IbraStandaloneInstaller
{
    public const string FileName = "VODKA-IBRA-v1.0.0-win-x64.exe";
    public const string Url = "https://github.com/ibrata2/vodka-ibra/releases/download/v1.0.0/" + FileName;
    public const long Size = 162003980;
    public const string Digest = "88e7e619b83f6d6f7675cf6dfb0b1e2227554c58b7096ce675fe54776b696e72";

    public static async Task InstallAsync(HttpClient http, string destination, CancellationToken ct)
    {
        using var response = await http.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != Size)
            throw new InvalidDataException("Unexpected download size.");
        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await InstallVerifiedAsync(source, destination, Size, Digest, ct);
    }

    internal static async Task InstallVerifiedAsync(Stream input, string destination, long size, string digest, CancellationToken ct)
    {
        var path = Path.GetFullPath(destination);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long total = 0;
            var buffer = new byte[128 * 1024];
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length, true))
            {
                int n;
                while ((n = await input.ReadAsync(buffer.AsMemory(), ct)) != 0)
                {
                    total += n;
                    if (total > size) throw new InvalidDataException("Unexpected download size.");
                    hash.AppendData(buffer, 0, n);
                    await file.WriteAsync(buffer.AsMemory(0, n), ct);
                }
                await file.FlushAsync(ct);
            }
            if (total != size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Download integrity verification failed.");
            ct.ThrowIfCancellationRequested();
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
