// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Models;
using AmericasLauncher.Services;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

// One slot per scenario: each id gets its own sources\ and releases\ folder.
static RunnerProfile CustomRunner(string id) => new()
{
    Id = id,
    Name = "Custom Runner",
    GitUrl = "https://github.com/recompdev/tequila",
    Exe = @"target\release\tequila.exe",
};

// A build-tree pack the way a larp-family build (Tequila and forks) writes it: target\shader-replace.
const string shaderName = "0123456789abcdef.compute.dxil";

var root = Directory.CreateTempSubdirectory("Custom shaders ");
try
{
    RunnerService.CustomRunnersRoot = root.FullName;

    // A custom build that produced its own pack installs it beside the built exe.
    var p = CustomRunner("custom");
    var source = RunnerService.SourceDir(p);
    Directory.CreateDirectory(Path.Combine(source, "target", "shader-replace"));
    File.WriteAllText(Path.Combine(source, "target", "shader-replace", shaderName), "compiled");
    Directory.CreateDirectory(Path.Combine(source, "target", "release"));
    File.WriteAllText(RunnerService.SourceExePath(p), "runner");

    if (!await RunnerService.InstallBuildShadersAsync(p, alreadyBuilt: false, log: _ => { }, ct: CancellationToken.None))
        throw new InvalidOperationException("A custom build's own pack was not installed");
    Check(File.Exists(Path.Combine(source, "target", "release", "shader-replace", shaderName)),
        "The built pack did not reach the folder beside the exe");

    // A fresh build whose shader step produced nothing still runs when the installed
    // release carries a pack: that one is put beside the build instead.
    var second = CustomRunner("custom2");
    var secondSource = RunnerService.SourceDir(second);
    Directory.CreateDirectory(Path.Combine(secondSource, "target", "release"));
    File.WriteAllText(RunnerService.SourceExePath(second), "runner");
    var release = RunnerService.ReleaseDir(second);
    Directory.CreateDirectory(release);
    File.WriteAllLines(Path.Combine(release, ".al-release.txt"),
    [
        "tag=v0.5.0", @"exe=tequila.exe", "asset=tequila-win64.zip",
        "prerelease=0", "active=0", "url=https://github.com/recompdev/tequila",
    ]);
    File.WriteAllText(Path.Combine(secondSource, "tequila.exe"), "release runner");
    Directory.CreateDirectory(Path.Combine(release, "shader-replace"));
    File.WriteAllText(Path.Combine(release, "shader-replace", shaderName), "packaged");

    if (!await RunnerService.InstallBuildShadersAsync(second, alreadyBuilt: false, log: _ => { }, ct: CancellationToken.None))
        throw new InvalidOperationException("The installed release's pack was not installed");
    Check(File.Exists(Path.Combine(secondSource, "target", "release", "shader-replace", shaderName)),
        "The release pack did not reach the folder beside the built exe");

    // No pack anywhere: the build is left alone and the check reports success.
    var third = CustomRunner("custom3");
    var thirdSource = RunnerService.SourceDir(third);
    Directory.CreateDirectory(Path.Combine(thirdSource, "target", "release"));
    File.WriteAllText(RunnerService.SourceExePath(third), "runner");
    if (!await RunnerService.InstallBuildShadersAsync(third, alreadyBuilt: false, log: _ => { }, ct: CancellationToken.None))
        throw new InvalidOperationException("A build without any pack failed the shader step");
    Check(!Directory.Exists(Path.Combine(thirdSource, "target", "release", "shader-replace")),
        "A build without any pack grew a shader folder");

    // A known runner keeps its own handling: vodka still installs from its build.
    var vodka = ConfigService.ParseRunners(
        new StreamReader(typeof(ConfigService).Assembly.GetManifestResourceStream("Data/runners.json")!).ReadToEnd())!
        .Single(r => r.Id == "vodka");
    var vodkaSource = RunnerService.SourceDir(vodka);
    Directory.CreateDirectory(Path.Combine(vodkaSource, "target", "shader-replace"));
    File.WriteAllText(Path.Combine(vodkaSource, "target", "shader-replace", shaderName), "compiled");
    Directory.CreateDirectory(Path.Combine(vodkaSource, "target", "release"));
    File.WriteAllText(RunnerService.SourceExePath(vodka), "runner");
    if (!await RunnerService.InstallBuildShadersAsync(vodka, alreadyBuilt: false, log: _ => { }, ct: CancellationToken.None))
        throw new InvalidOperationException("Vodka's own pack was not installed");
    Check(File.Exists(Path.Combine(vodkaSource, "target", "release", "shader-replace", shaderName)),
        "Vodka's pack did not reach the folder beside the exe");

    Console.WriteLine("CustomShadersChecks passed");
}
finally
{
    RunnerService.CustomRunnersRoot = "";
    try { root.Delete(recursive: true); } catch { /* a read-only file must not fail the check */ }
}
