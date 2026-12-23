// SPDX-License-Identifier: GPL-2.0-only
using System.Collections.Concurrent;
using System.Diagnostics;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

using var reader = new StreamReader(typeof(ConfigService).Assembly.GetManifestResourceStream("Data/runners.json")!);
var vodka = ConfigService.ParseRunners(reader.ReadToEnd())!.Single(p => p.Id == "vodka");
var steps = VodkaBuild.Steps(vodka).ToArray();
Check(steps.Select(s => s.Command).SequenceEqual(vodka.BuildCommands.Skip(1)), "Wrong commands after folding the target");
Check(steps[0].UseV3 && steps.Skip(1).All(s => !s.UseV3), "Only the Cargo step should request v3");

foreach (var other in new[]
{
    new RunnerProfile { Id = "custom", BuildCommands = vodka.BuildCommands },
    new RunnerProfile { Id = "vodka", BuildCommands = ["set RUSTFLAGS=-C opt-level=2", vodka.BuildCommands[1]] },
    new RunnerProfile { Id = "vodka", BuildCommands = [vodka.BuildCommands[0], "cargo build --release"] }
})
{
    var original = VodkaBuild.Steps(other).ToArray();
    Check(original.All(s => !s.UseV3) && original.Select(s => s.Command).SequenceEqual(other.BuildCommands),
        "Changed another runner or a hand-edited command");
}

const string key = "CARGO_ENCODED_RUSTFLAGS";
const string link = "-Clink-arg=C:\\Build Tools\\exports.obj\u001f-Clink-arg=/EXPORT:D3D12SDKVersion,DATA";
var agility = new Dictionary<string, string?> { [key] = link };
Check(VodkaBuild.CommandEnvironment(false, agility) == agility, "Changed a non-Cargo step");
Check(VodkaBuild.CargoEnvironment(null, false, null, null) == null, "Enabled v3 on an unsupported CPU");
Check(VodkaBuild.CargoEnvironment(agility, false, null, null)?[key] == link, "Lost Agility on an older CPU");
Check(VodkaBuild.CargoEnvironment(null, true, "custom", null) == null, "Replaced inherited RUSTFLAGS");
Check(VodkaBuild.CargoEnvironment(null, true, null, "custom") == null, "Replaced inherited encoded flags");
Check(VodkaBuild.CargoEnvironment(agility, true, "-C opt-level=2", null)?[key] == "-C\u001fopt-level=2\u001f" + link,
    "Failed to combine plain flags with Agility");
Check(VodkaBuild.CargoEnvironment(agility, true, "ignored", "custom")?[key] == "custom\u001f" + link,
    "Encoded flags should take precedence");

// Run the bundled command in a fresh shell with a stub Cargo. Never build or download a runner.
var root = Directory.CreateTempSubdirectory("Vodka build ");
try
{
    File.WriteAllText(Path.Combine(root.FullName, "cargo.cmd"), "@echo [%RUSTFLAGS%][%CARGO_ENCODED_RUSTFLAGS%]\r\n");
    string RunCargo(IReadOnlyDictionary<string, string?>? environment)
    {
        var start = new ProcessStartInfo("cmd.exe", "/d /c " + steps[0].Command)
        {
            WorkingDirectory = root.FullName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        start.Environment["PATH"] = root.FullName;
        start.Environment.Remove("RUSTFLAGS");
        start.Environment.Remove(key);
        if (environment != null) LaunchOptionsService.Apply(start.Environment, environment);
        using var cargo = Process.Start(start)!;
        var flags = cargo.StandardOutput.ReadToEnd().Trim();
        cargo.WaitForExit();
        Check(cargo.ExitCode == 0, "Stub Cargo failed");
        return flags;
    }

    Check(RunCargo(VodkaBuild.CargoEnvironment(agility, true, null, null)) == "[][-C\u001ftarget-cpu=x86-64-v3\u001f" + link + "]",
        "Lost the target or the Agility arguments");
    Check(agility[key] == link, "Modified the original Agility arguments");
    Check(RunCargo(VodkaBuild.CargoEnvironment(null, true, null, null)) == "[-C target-cpu=x86-64-v3][]",
        "Retry without Agility lost the CPU target");
    var workDir = root.CreateSubdirectory("unpacked").FullName;
    foreach (var runtime in new[] { "dlss", "streamline", "fsr", "xess" })
    {
        var path = Path.Combine(workDir, runtime);
        Check(LaunchService.ResolvePresetValue(vodka, @"{sourceDir}\" + runtime, root.FullName, workDir) == null,
            "A missing Vodka runtime must be left unset.");
        Directory.CreateDirectory(path);
        foreach (var prefix in new[] { @"{sourceDir}\", @"{sourceDir}\target\release\" })
            Check(LaunchService.ResolvePresetValue(vodka, prefix + runtime, root.FullName, workDir) == path,
                "Vodka must use the runtime beside its executable: " + runtime);
    }

    await CheckShaderInstallationAsync(root.CreateSubdirectory("Player's runners"));
    Console.WriteLine("Vodka build checks passed.");
}
finally
{
    root.Delete(recursive: true);
}

static async Task CheckShaderInstallationAsync(DirectoryInfo root)
{
    // Exercise both Build paths with an existing exe and no Cargo commands or SDK downloads.
    RunnerService.CustomRunnersRoot = root.FullName;
    Environment.SetEnvironmentVariable("AMERICAS_AGILITY", "0");
    Environment.SetEnvironmentVariable("DXC", "unused");
    var runner = new RunnerService();
    var config = new AppConfig();
    var log = new ConcurrentQueue<string>();
    const string shader = "0aa7934094794dbf.compute.dxil";

    RunnerProfile PrepareBuild(string id)
    {
        var profile = new RunnerProfile { Id = id, Exe = @"target\release\vodka.exe" };
        var source = Directory.CreateDirectory(RunnerService.SourceDir(profile));
        source.CreateSubdirectory(".git");
        source.CreateSubdirectory(@"target\release");
        File.WriteAllText(RunnerService.SourceExePath(profile), "");
        var local = source.CreateSubdirectory(@"target\shader-replace");
        File.WriteAllText(Path.Combine(local.FullName, shader), "local");
        return profile;
    }

    var rdna = PrepareBuild("vodka-rdna");
    var repo = new DirectoryInfo(RunnerService.SourceDir(rdna));
    var pack = repo.CreateSubdirectory(@"target\release\shader-replace");
    var installed = Path.Combine(pack.FullName, shader);
    var extra = Path.Combine(pack.FullName, "1234567890abcdef.compute.dxil");
    File.WriteAllText(extra, "keep");

    var script = Path.Combine(repo.CreateSubdirectory("scripts").FullName, "get-runtimes.ps1");
    const string runtimeScript = """
        param([string]$Destination, [string[]]$Components)
        $runtimes = @{
            Shaders = @{}
        }
        $ErrorActionPreference = 'Stop'
        if ($Components.Count -ne 1 -or $Components[0] -ne 'Shaders') { throw 'Wrong components' }
        """;
    File.WriteAllText(script, runtimeScript + "\n" + """
        $file = Join-Path $Destination 'shader-replace\0aa7934094794dbf.compute.dxil'
        [IO.File]::WriteAllText($file, 'verified')
        """);
    Task<bool> BuildRdna() => runner.BuildAsync(rdna, config, log.Enqueue);
    Check(await BuildRdna() && File.ReadAllText(installed) == "verified" && File.Exists(extra),
        "RDNA did not use its runtime script or replaced the full pack with the local subset");

    // RDNA must also repair the pack when Cargo produced no local replacements.
    Directory.Delete(Path.Combine(repo.FullName, "target", "shader-replace"), recursive: true);
    File.Delete(installed);
    Check(await BuildRdna() && log.Any(line => line.StartsWith("Already built")) && File.ReadAllText(installed) == "verified",
        "An unchanged RDNA build did not repair the missing shader");

    File.WriteAllText(script, runtimeScript + "\nexit 1");
    Check(!await BuildRdna() && File.ReadAllText(installed) == "verified" && File.Exists(extra),
        "A failed RDNA download was ignored or replaced the previous pack");

    // A successful script exit alone does not mean the runner can load a shader.
    File.WriteAllText(script, runtimeScript + "\nexit 0");
    File.Delete(extra);
    var nested = pack.CreateSubdirectory("nvidia-od");
    File.WriteAllText(Path.Combine(nested.FullName, shader), "variant");
    File.WriteAllText(installed, "");
    Check(!await BuildRdna(), "RDNA accepted an empty shader or a nested variant as the main pack");
    pack.Delete(recursive: true);
    Check(!await BuildRdna(), "RDNA accepted a missing shader folder");

    await CheckLegacyRdnaAsync(repo, script, BuildRdna);

    var vodka = PrepareBuild("vodka");
    var vodkaPack = Path.Combine(RunnerService.SourceDir(vodka), "target", "release", "shader-replace");
    Check(await runner.BuildAsync(vodka, config, log.Enqueue) && File.ReadAllText(Path.Combine(vodkaPack, shader)) == "local",
        "Regular Vodka should still install the local pack without a runtime script");
    File.WriteAllText(Path.Combine(vodkaPack, "removed.dxil"), "old");
    Check(await runner.BuildAsync(vodka, config, log.Enqueue), "Regular Vodka failed to replace its pack");
    CheckQuarantine(Directory.GetParent(vodkaPack)!.FullName, "removed.dxil");
}

static void CheckQuarantine(string output, params string[] expected)
{
    var quarantine = Path.Combine(output, "shader-replace-quarantine");
    var batch = Directory.GetDirectories(quarantine).Single();
    var files = Directory.GetFiles(batch, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(batch, file));
    Check(files.Order().SequenceEqual(expected.Order()), "Quarantine should contain only files absent from the new pack");
}

static async Task CheckLegacyRdnaAsync(DirectoryInfo repo, string script, Func<Task<bool>> build)
{
    const string first = "0000000000000001.compute";
    const string second = "0000000000000002.pixel";
    const string retired = "0000000000000003.mesh";
    var sources = repo.CreateSubdirectory(@"shaders\replace");
    var local = repo.CreateSubdirectory(@"target\shader-replace");
    var pack = repo.CreateSubdirectory(@"target\release\shader-replace");
    var gpu = repo.CreateSubdirectory(@"crates\larp-gpu\src");
    File.WriteAllText(Path.Combine(gpu.FullName, "shader_replace.rs"), $"const RETIRED: &[&str] = &[\"{retired}\"];");
    const string legacyScript = """
        $runtimes = @{
            D3D12 = @{}
        }
        throw 'A legacy script must not be used to download shaders'
        """;
    File.WriteAllText(script, legacyScript);
    foreach (var stem in new[] { first, second, retired })
    {
        File.WriteAllText(Path.Combine(sources.FullName, stem + ".hlsl"), stem);
        File.WriteAllText(Path.Combine(local.FullName, stem + ".dxil"), new string('x', 64));
    }

    var previous = Path.Combine(pack.FullName, first + ".dxil");
    File.WriteAllText(previous, "previous");
    File.WriteAllText(Path.Combine(sources.FullName, first + ".views"), "metadata");
    Check(!await build() && File.ReadAllText(previous) == "previous", "Installed an incomplete legacy pack");

    File.WriteAllText(Path.Combine(local.FullName, first + ".views"), "metadata");
    var include = Path.Combine(sources.FullName, "common.hlsli");
    File.WriteAllText(include, "shared");
    File.SetLastWriteTimeUtc(include, DateTime.UtcNow.AddMinutes(1));
    Check(!await build() && File.ReadAllText(previous) == "previous", "Installed shaders older than a shared include");
    File.SetLastWriteTimeUtc(include, DateTime.UtcNow.AddMinutes(-1));

    Check(await build() && File.ReadAllText(previous) == new string('x', 64)
        && File.Exists(Path.Combine(pack.FullName, second + ".dxil"))
        && File.Exists(Path.Combine(pack.FullName, first + ".views"))
        && !File.Exists(Path.Combine(pack.FullName, retired + ".dxil")), "Wrong legacy RDNA pack");

    // Even a complete local pack must not mask a missing script or a failed download.
    File.WriteAllText(previous, "keep");
    File.Delete(script);
    Check(!await build() && File.ReadAllText(previous) == "keep", "Missing script triggered a local install");
    await CheckRdnaInstallerSwitchAsync(pack, script, legacyScript, build);
}

static async Task CheckRdnaInstallerSwitchAsync(DirectoryInfo pack, string script, string legacyScript, Func<Task<bool>> build)
{
    var previous = Path.Combine(pack.FullName, "0000000000000001.compute.dxil");
    var output = pack.Parent!.FullName;
    var fingerprint = Path.Combine(output, "shader-replace.sha256");
    var manifest = Path.Combine(output, "shader-pack-manifest.json");
    var variant = pack.CreateSubdirectory("nvidia-od");
    File.WriteAllText(Path.Combine(variant.FullName, "variant.dxil"), "variant");

    // The real script can fail while replacing the second file, after the first has been written.
    const string download = """
        param([string]$Destination, [string[]]$Components)
        $ErrorActionPreference = 'Stop'
        $runtimes = @{
            Shaders = @{}
        }
        $pack = Join-Path $Destination 'shader-replace'
        [IO.Directory]::CreateDirectory($pack) | Out-Null
        [IO.File]::WriteAllText((Join-Path $pack '0000000000000001.compute.dxil'), 'downloaded')
        """;
    File.WriteAllText(script, download + "\nexit 1");
    Check(!await build() && File.ReadAllText(previous) == "keep", "A partial download changed the legacy pack");

    Check(File.Exists(fingerprint) && !File.Exists(manifest), "Failed download changed the legacy fingerprint");
    var runtimeScript = download + "\n" + """
        [IO.File]::WriteAllText((Join-Path $Destination 'shader-pack-manifest.json'), '{}')
        """;
    File.WriteAllText(script, runtimeScript);

    // Block the new manifest after the old pack has been set aside.
    var blocker = Directory.CreateDirectory(manifest);
    Check(!await build() && File.ReadAllText(previous) == "keep" && File.Exists(fingerprint),
        "Failed switch did not restore the previous pack and its fingerprint");
    blocker.Delete();
    var quarantine = Path.Combine(output, "shader-replace-quarantine");
    Check(!Directory.Exists(quarantine), "Failed switch created a quarantine");

    Check(await build() && File.ReadAllText(previous) == "downloaded"
        && File.Exists(manifest) && !File.Exists(fingerprint)
        && Directory.GetFiles(pack.FullName).Length == 1, "Mixed legacy and downloaded packs");
    string[] removed = ["0000000000000001.compute.views", "0000000000000002.pixel.dxil", @"nvidia-od\variant.dxil"];
    CheckQuarantine(output, removed);
    Check(!Directory.EnumerateDirectories(output, ".rdna-*").Any(), "Left a temporary RDNA pack behind");

    // The local pack contains every downloaded path. Switching back should add nothing to quarantine.
    File.WriteAllText(script, legacyScript);
    Check(await build() && File.ReadAllText(previous) == new string('x', 64)
        && File.Exists(fingerprint) && !File.Exists(manifest),
        "Switching back to legacy RDNA did not restore the local pack and its fingerprint");
    CheckQuarantine(output, removed);
    Check(!Directory.EnumerateDirectories(output, ".rdna-*").Any(), "Left a temporary RDNA pack behind");

    // If quarantine is blocked, the new pack remains active and the removed files must survive cleanup.
    Directory.Move(quarantine, quarantine + ".saved");
    File.WriteAllText(quarantine, "blocked");
    File.WriteAllText(script, runtimeScript);
    Check(await build() && File.ReadAllText(previous) == "downloaded", "Cleanup failure invalidated a successful switch");
    var backup = Directory.GetDirectories(output, ".rdna-*.previous").Single();
    Check(File.ReadAllText(Path.Combine(backup, "shader-replace", "0000000000000001.compute.views")) == "metadata",
        "Cleanup deleted a file that could not be quarantined");
}
