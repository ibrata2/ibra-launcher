// SPDX-License-Identifier: GPL-2.0-only
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using AmericasLauncher.Services;

int checks = 0;
void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
    checks++;
}
void Reject(Action action, string message)
{
    try { action(); }
    catch (Exception ex) when (ex is IOException or InvalidDataException or BadImageFormatException or OperationCanceledException)
    {
        checks++;
        return;
    }
    throw new Exception(message);
}

static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);
var file = Json("""
    {"mods":[{"id":"one","repo":"sample/One","name":"One","category":"menus",
      "gh":{"description":"Photo mode","release":{"tag":"v1"},"stars":12}},
      {"id":"removed","repo":"sample/gone","name":"Removed","hidden":true},
      {"id":"archived","repo":"sample/old","name":"Archive","gh":{"archived":true}},
      {"id":"previous","repo":"sample/previous","name":"No longer listed"}]}
    """);
var live = Json("""
    {"mods":[{"id":"one","name":"First","status":"listed","category":"menus","also":["fun"],
      "repo":"sample/One","repoUrl":"file:///bad","releases":[{"externalUrl":"file:///bad"}],
      "likes":11,"works":[{"build":"cnf","name":"LarpCity","yes":3,"n":4},{"build":"vodka","name":"Vodka","yes":2,"n":4},{"build":"invalid","yes":4,"n":1}]},
      {"id":"one","name":"Duplicate","status":"listed","repo":"other/duplicate"},
      {"id":"other","name":"Launcher","status":"listed","repo":"sample/launcher","category":"launchers"},
      {"id":"removed","repo":"sample/gone","name":"Removed","status":"listed"},
      {"id":"archived","repo":"sample/old","name":"Archive","status":"listed"},
      {"id":"unsafe","repo":"example/../bad","name":"Unsafe","status":"listed"},
      {"id":"draft","repo":"sample/pending","name":"Pending","status":"nominated"},null,42]}
    """);
var catalog = PortwatchCatalog.Parse(file, live);
Check(catalog.Mods.Count == 2 && !catalog.SnapshotOnly, "Unlisted, hidden, archived, malformed or duplicate entries leaked.");
var mod = catalog.Mods.First();
Check(mod.Name == "First" && mod.Likes == 11 && mod.Version == "v1" && mod.Stars == 12, "Feed join failed.");
Check(mod.Matches("PHOTO", "fun", "cnf") && mod.Matches("samPle", null, null), "Search or secondary categories failed.");
Check(!mod.Matches("", "fun", "vodka") && !mod.Matches("", null, "missing") && mod.Reports.Count == 2, "Bad compatibility filter.");
Check(mod.RepoUrl == "https://github.com/sample/One" && mod.ProjectUrl.EndsWith("/mods/#one"), "Unsafe project URL.");
Check(!catalog.Mods[1].CanCheckRelease, "Launcher offered as a mod.");
Check((mod with { Name = "Kerosene" }).BuiltIn == null, "A display name selected a built-in command.");
Check((mod with { Repo = "Sumo1433/SumoNoir-Achievements" }).BuiltIn == "SumoNoir Achievements", "Achievements should use its own installer.");
Check((mod with { Repo = "kunaiss/GTA-6-Custom-Radio-Station" }).BuiltIn == "Custom Radio", "Radio should use its own installer.");
Check(!(mod with { Host = "gitlab.com" }).CanCheckRelease, "Unrecognized forge treated as GitHub.");
Check(PortwatchCatalog.Parse(file, default) is { SnapshotOnly: true, Mods.Count: 2 }, "Snapshot fallback.");
Check(PortwatchCatalog.Parse(default, live).Mods.Count == 4, "Live-only feed.");
Reject(() => PortwatchCatalog.Parse(default, default), "Outage appeared as an empty catalog.");

byte[] script = "-- offline test fixture"u8.ToArray();
var hash = Convert.ToHexString(SHA256.HashData(script));
var release = $$"""
    {"tag_name":"v1","assets":[
      {"name":"demo.luau","size":{{script.Length}},"state":"uploaded","digest":"sha256:{{hash}}","browser_download_url":"https://untrusted.invalid"},
      {"name":"setup.exe","size":3,"state":"uploaded","digest":"sha256:{{hash}}"},
      {"name":"Project-SDK.zip","size":3,"state":"uploaded","digest":"sha256:{{hash}}"},
      {"name":"unverified.zip","size":3,"state":"uploaded"},
      {"name":"too-big.dll","size":999999999,"state":"uploaded","digest":"sha256:{{hash}}"}]}
    """;
var redirect = "https://release-assets.githubusercontent.com/package";
using var http = new HttpClient(new FakeHandler(uri => uri.AbsoluteUri switch
{
    "https://api.github.com/repos/sample/One/releases/latest" => new() { Content = new StringContent(release) },
    "https://github.com/sample/One/releases/download/v1/demo.luau" =>
        new(HttpStatusCode.Redirect) { Headers = { Location = new Uri(redirect) } },
    "https://release-assets.githubusercontent.com/package" => new() { Content = new ByteArrayContent(script) },
    _ => throw new Exception("Unexpected request " + uri)
}));
var client = new PortwatchClient(http);
var asset = (await client.ReleasesAsync(mod, default)).Single();
using (var download = await client.DownloadAsync(asset, null, default))
    Check(download.Length == script.Length && download.Position == 0, "Verified download could not be read.");
Reject(() => client.DownloadAsync(asset with { Size = 2 }, null, default).GetAwaiter().GetResult(), "Wrong size accepted.");
Reject(() => client.DownloadAsync(asset with { Sha256 = new string('0', 64) }, null, default).GetAwaiter().GetResult(), "Bad digest accepted.");
redirect = "https://release-assets.githubusercontent.com.invalid/package";
Reject(() => client.DownloadAsync(asset, null, default).GetAwaiter().GetResult(), "Untrusted redirect followed.");

static MemoryStream Archive(params (string Name, byte[] Content)[] entries)
{
    var stream = new MemoryStream();
    using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        foreach (var (name, content) in entries)
        {
            var entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
            if (name.EndsWith("link.asi")) entry.ExternalAttributes = unchecked((int)0xa1ff0000);
            using var output = entry.Open();
            output.Write(content);
        }
    stream.Position = 0;
    return stream;
}

var temp = Directory.CreateTempSubdirectory("portwatch-test-");
try
{
    var bin = Directory.CreateDirectory(Path.Combine(temp.FullName, "runner", "bin")).FullName;
    var exe = Path.Combine(bin, "stand-in.exe");
    File.WriteAllText(exe, "test");
    var runner = new PortwatchRunner("cnf", "LarpCity", exe, Path.Combine(temp.FullName, "runner", "mods"));
    var other = runner with { Name = "Other", Mods = Path.Combine(temp.FullName, "other", "mods") };
    void Bad(string name, byte[] data)
    {
        using var zip = Archive((name, data));
        Reject(() => PortwatchPackage.Prepare(zip, "mod.zip", runner, default).Dispose(), "Accepted " + name);
    }
    foreach (string path in new[] { "../escape.luau", "scripts/../escape.luau", @"scripts\..\escape.luau",
        "scripts/stream:bad.luau", "C:/out.luau", "/out.luau", "scripts/NUL.luau", "mods/link.asi", "mods/fake.dll",
        "install.cmd", "scripts/test.luau", "mods/test.exe", "plugins/mod.asi" }) Bad(path, script);
    File.WriteAllText(Path.Combine(bin, "vise.ini"), "");
    Bad("test.asi", File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "version.dll")));
    File.WriteAllText(Path.Combine(bin, "vise_core.dll"), "fixture");
    var plugins = Directory.CreateDirectory(Path.Combine(bin, "plugins")).FullName;
    File.WriteAllText(Path.Combine(plugins, "vise-luau.asi"), "");
    Bad("scripts/error.luau", "<html>Error</html>"u8.ToArray());
    using (var duplicate = Archive(("scripts/Test.luau", script), ("scripts/test.luau", script)))
        Reject(() => PortwatchPackage.Prepare(duplicate, "mod.zip", runner, default).Dispose(), "Case collision accepted.");
    using (var damaged = Archive(("scripts/test.luau", script)))
    {
        damaged.GetBuffer()[damaged.GetBuffer().AsSpan().IndexOf(script)] ^= 1;
        Reject(() => PortwatchPackage.Prepare(damaged, "mod.zip", runner, default).Dispose(), "Corrupt ZIP accepted.");
    }

    var target = Path.Combine(bin, "scripts", "example.luau");
    using var sample = Archive(("Example/README.md", script), ("Example/bin/scripts/example.luau", script),
        ("Example/bin/scripts/lib/helpers.luau", script), ("Example/source/build.cmd", script));
    using var plan = PortwatchPackage.Prepare(sample, "demo.zip", runner, default);
    Check(plan.Paths.Count() == 2 && plan.Paths.Contains(target) && !Directory.Exists(Path.GetDirectoryName(target)), "Preview changed folders.");
    Reject(() => plan.Install(() => other, default), "Stale runner accepted.");
    Reject(() => plan.Install(() => runner, new CancellationToken(true)), "Cancelled install succeeded.");
    int calls = 0;
    Reject(() => plan.Install(() => ++calls == 1 ? runner : null, default), "Changed runner after staging.");
    Check(!Directory.Exists(Path.GetDirectoryName(target)), "Staging was not rolled back.");
    plan.Install(() => runner, default);
    Check(File.ReadAllBytes(target).SequenceEqual(script) && File.Exists(Path.Combine(bin, "scripts", "lib", "helpers.luau")), "Scripts misplaced.");
    Check(!Directory.Exists(other.Mods) && !File.Exists(Path.Combine(bin, "build.cmd")), "Unselected paths were written.");
    File.WriteAllText(target, "player copy");
    Reject(() => plan.Install(() => runner, default), "Existing mod replaced.");
    Check(File.ReadAllText(target) == "player copy", "Existing file was changed.");

    // A local Windows library is a valid x64 PE fixture. It is copied as data and never loaded.
    var library = File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "version.dll"));
    foreach (var path in new[] { "src/build.dll", "unrelated/tool.dll", "bin/proxy.dll", "hid.dll", "scripts/misplaced.dll",
        "plugins/misplaced.dll", "mods/inner/dependency.dll", "mods/xinput1_4.dll" }) Bad(path, library);
    Bad("mods/script.luau", script);
    Bad("scripts/unsafe\u202e.luau", script);
    Bad("plugins/script.luau", script);
    foreach (var path in new[] { "README.exe", "install.bat", "scripts/config.ini", "mods/folder/../missing.md" })
    {
        using var mixed = Archive(("mods/Example.dll", library), (path, script));
        Reject(() => PortwatchPackage.Prepare(mixed, "mixed.zip", runner, default).Dispose(), "Partial or unsafe package " + path);
    }
    var separate = runner with { AllowPlugins = false };
    using var separateDll = PortwatchPackage.Prepare(new MemoryStream(library), "out-of-game.dll", separate, default);
    Check(separateDll.Paths.Single() == Path.Combine(runner.Mods!, "out-of-game.dll"), "Separate mod folder should remain available.");
    Reject(() => PortwatchPackage.Prepare(new MemoryStream(script), "sample.luau", separate, default).Dispose(), "Script routed to protected game folder.");
    Reject(() => PortwatchPackage.Prepare(new MemoryStream(library), "test.asi", separate, default).Dispose(), "Plugin routed to protected game folder.");
    using var flat = PortwatchPackage.Prepare(new MemoryStream(library), "fp_drivecam.dll", runner, default);
    Check(flat.Paths.Single() == Path.Combine(runner.Mods!, "fp_drivecam.dll") && flat.UsesModsFolder, "Direct DLL routing.");
    Reject(() => PortwatchPackage.Prepare(new MemoryStream(library), "mod.dll", runner with { Mods = null }, default).Dispose(), "Unsupported DLL target.");
    var x86 = library.ToArray();
    int offset = BitConverter.ToInt32(x86, 60) + 4;
    x86[offset] = 0x4c;
    x86[offset + 1] = 1;
    Bad("32-bit.dll", x86);
    using var nested = Archive(("Larp/mods/FPV.dll", library), ("Larp/mods/FPV/lib.dll", library),
        ("Larp/mods/FPV/config.toml", script), ("licenses/README.txt", script));
    using var fpv = PortwatchPackage.Prepare(nested, "fpv.zip", runner, default);
    Check(fpv.Paths.Count() == 3 && fpv.Paths.Contains(Path.Combine(runner.Mods!, "FPV", "lib.dll")), "Preserve nested DLL dependencies.");
    using var combined = Archive(("Flight-v1/bin/plugins/Flight.asi", library), ("Flight-v1/bin/plugins/Flight/Flight.ini", script),
        ("Flight-v1/bin/scripts/Flight.luau", script), ("Flight-v1/README.en.md", script));
    using var flight = PortwatchPackage.Prepare(combined, "Flight.zip", runner, default);
    Check(flight.Paths.Count() == 3 && !flight.UsesModsFolder && flight.Paths.Contains(Path.Combine(plugins, "Flight", "Flight.ini")),
        "Plugin + script layout.");
    using var zippedDll = Archive(("mods/Example.dll", library), ("README.md", script));
    using var dll = PortwatchPackage.Prepare(zippedDll, "Example.zip", runner, default);
    dll.Install(() => runner, default);
    Check(File.ReadAllBytes(Path.Combine(runner.Mods!, "Example.dll")).SequenceEqual(library), "DLL missed the selected mods root.");
    using var asi = PortwatchPackage.Prepare(new MemoryStream(library), "Plugin.asi", runner, default);
    Check(asi.Paths.Single() == Path.Combine(plugins, "Plugin.asi"), "VISE plugin path.");
    File.WriteAllText(Path.Combine(runner.Mods!, "ViceHook.dll"), "");
    Reject(() => asi.Install(() => runner, default), "Loader changed after preview.");
    using var vice = Archive(("mods/Plugin.asi", library), ("mods/Plugin/images/test.png", script));
    using var hook = PortwatchPackage.Prepare(vice, "hook.zip", runner, default);
    Check(hook.Paths.Contains(Path.Combine(runner.Mods!, "Plugin.asi")), "Explicit ViceHook mod layout.");
    var lateCopy = Path.Combine(runner.Mods!, "Plugin.asi");
    calls = 0;
    Reject(() => hook.Install(() =>
    {
        if (++calls == 2) File.WriteAllText(lateCopy, "user copy");
        return runner;
    }, default), "A late collision was overwritten.");
    Check(File.ReadAllText(lateCopy) == "user copy" && !Directory.Exists(Path.Combine(runner.Mods!, "Plugin"))
        && !Directory.EnumerateFiles(runner.Mods!, "*.tmp").Any(), "Collision did not preserve player files and roll back staging.");

    if (args.Contains("--live"))
    {
        var real = new PortwatchClient();
        var listed = await real.FetchAsync(default);
        Console.WriteLine($"Portwatch returned {listed.Mods.Count} visible projects. Snapshot only: {listed.SnapshotOnly}.");
        // Explicit opt-in only. Preview against a synthetic runner without installing or executing the download.
        File.Delete(Path.Combine(runner.Mods!, "ViceHook.dll"));
        foreach (var repo in args.SkipWhile(arg => arg != "--live").Skip(1).DefaultIfEmpty("PEVsufferer/ViceCam"))
        {
            var project = listed.Mods.Single(m => string.Equals(m.Repo, repo, StringComparison.OrdinalIgnoreCase));
            var releaseFile = (await real.ReleasesAsync(project, default)).Single();
            using var fileStream = await real.DownloadAsync(releaseFile, null, default);
            using var preview = PortwatchPackage.Prepare(fileStream, releaseFile.Name, runner, default);
            Check(preview.Paths.All(p => p.StartsWith(temp.FullName + Path.DirectorySeparatorChar) && !File.Exists(p)),
                "Preview must stay inside the fixture without installing.");
            Console.WriteLine($"Checked {project.Repo} {releaseFile.Tag} · SHA256 {releaseFile.Sha256} · preview only: " +
                $"{preview.Paths.Count()} files, {Path.GetFileName(preview.Paths.First())}");
        }
    }
}
finally { temp.Delete(recursive: true); }
Console.WriteLine($"Passed {checks} Portwatch catalog and install checks.");

sealed class FakeHandler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
        Task.FromResult(respond(request.RequestUri!));
}
