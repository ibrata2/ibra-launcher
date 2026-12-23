// SPDX-License-Identifier: GPL-2.0-only
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AmericasLauncher.Services;

/// <summary>
/// truekeys (github.com/FiveNine/truekeys): keyboard and mouse controls for the console build of a game. A release
/// zip holds truekeys.exe (the app, which also installs and uninstalls with --install / --uninstall) and truekeys.dll
/// (they must stay together, in one folder). The launcher downloads the zip, checks it against the release's SHA-256
/// list when there is one, extracts it and runs truekeys.exe from the command line.
/// </summary>
public static class TrueKeysService
{
    public const string RepoUrl = "https://github.com/FiveNine/truekeys";
    public const string ReleasesUrl = "https://github.com/FiveNine/truekeys/releases";
    private const string ApiList = "https://api.github.com/repos/FiveNine/truekeys/releases?per_page=10";

    private static readonly Regex ZipAsset = new(@"^truekeys-.+-windows\.zip$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex SumsAsset = new(@"sha-?256", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex HashLine = new(@"^\s*([0-9a-fA-F]{64})\s+\*?(.+?)\s*$", RegexOptions.CultureInvariant);

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new GitHubRateLimitHandler()) { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("IbraLauncher");
        return client;
    }

    private static string LocalApp => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>Where the downloaded packages are kept, one folder per release tag.</summary>
    public static string Root => Path.Combine(LocalApp, "IbraLauncher", "truekeys");

    public sealed record Release(string Tag, string ZipName, string ZipUrl, string? SumsUrl);

    /// <summary>The release has no SHA-256 list, so the download cannot be checked. The caller asks before it goes on.</summary>
    public sealed class UnverifiedReleaseException : Exception
    {
        public UnverifiedReleaseException() : base("This release has no SHA-256 list, so the download cannot be checked.") { }
    }

    /// <summary>The newest non-draft release with a Windows zip.</summary>
    public static async Task<Release> FetchLatestAsync(CancellationToken ct = default)
    {
        var json = await Http.GetStringAsync(ApiList, ct);
        using var doc = JsonDocument.Parse(json);
        foreach (var rel in doc.RootElement.EnumerateArray())
        {
            if (rel.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True) continue;
            var tag = rel.GetProperty("tag_name").GetString() ?? "";
            string? zipName = null, zipUrl = null, sums = null;
            foreach (var asset in rel.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                var url = asset.GetProperty("browser_download_url").GetString() ?? "";
                if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;
                if (ZipAsset.IsMatch(name)) { zipName = name; zipUrl = url; }
                else if (SumsAsset.IsMatch(name)) sums = url;
            }
            if (zipName != null && zipUrl != null)
                return new Release(tag, zipName, zipUrl, sums);
        }
        throw new InvalidOperationException("No truekeys release with a Windows zip was found.");
    }

    /// <summary>
    /// Makes sure the release is downloaded, checked and extracted, and returns the path of truekeys.exe.
    /// Throws <see cref="UnverifiedReleaseException"/> when there is no hash list and <paramref name="allowUnverified"/> is false.
    /// </summary>
    public static async Task<string> PrepareAsync(Release release, bool allowUnverified = false, CancellationToken ct = default)
    {
        var dir = Path.Combine(Root, Sanitize(release.Tag));
        var pkg = Path.Combine(dir, "package");
        var ready = FindInstaller(pkg);
        if (ready != null) return ready;

        Directory.CreateDirectory(dir);
        var zip = Path.Combine(dir, release.ZipName);
        using (var resp = await Http.GetAsync(release.ZipUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            await using var fs = File.Create(zip);
            await resp.Content.CopyToAsync(fs, ct);
        }

        if (release.SumsUrl != null)
        {
            var sums = await Http.GetStringAsync(release.SumsUrl, ct);
            var expected = ExpectedHash(sums, release.ZipName);
            if (expected == null)
            {
                File.Delete(zip);
                throw new InvalidOperationException($"{release.ZipName} is not in the release's SHA-256 list. The download was not used.");
            }
            string actual;
            using (var fs = File.OpenRead(zip)) actual = Convert.ToHexString(SHA256.HashData(fs));
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(zip);
                throw new InvalidOperationException($"{release.ZipName} does not match its SHA-256. The download was not used.");
            }
        }
        else if (!allowUnverified)
        {
            File.Delete(zip);
            throw new UnverifiedReleaseException();
        }

        if (Directory.Exists(pkg)) Directory.Delete(pkg, true);
        ZipFile.ExtractToDirectory(zip, pkg);
        File.Delete(zip);

        return FindInstaller(pkg)
            ?? throw new InvalidOperationException("truekeys.exe (with truekeys.dll beside it) was not found in the zip.");
    }

    /// <summary>An exe from an earlier download, if one is still on disk (uninstall works without a download).</summary>
    public static string? FindAnyInstaller()
    {
        if (!Directory.Exists(Root)) return null;
        return Directory.EnumerateDirectories(Root)
            .OrderByDescending(Directory.GetLastWriteTimeUtc)
            .Select(d => FindInstaller(Path.Combine(d, "package")))
            .FirstOrDefault(p => p != null);
    }

    /// <summary>truekeys.exe in the extracted package, only when truekeys.dll sits beside it (the app needs both).</summary>
    private static string? FindInstaller(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        return Directory.EnumerateFiles(folder, "truekeys.exe", SearchOption.AllDirectories)
            .FirstOrDefault(exe => File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "truekeys.dll")));
    }

    private static string? ExpectedHash(string sums, string fileName)
    {
        foreach (var line in sums.Split('\n'))
        {
            var m = HashLine.Match(line.TrimEnd('\r'));
            if (!m.Success) continue;
            var name = Path.GetFileName(m.Groups[2].Value.Trim());
            if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase)) return m.Groups[1].Value;
        }
        return null;
    }

    private static string Sanitize(string tag)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) tag = tag.Replace(c, '_');
        return tag;
    }
}
