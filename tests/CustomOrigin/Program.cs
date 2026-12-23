// SPDX-License-Identifier: GPL-2.0-only
using System.Collections.Concurrent;
using System.Diagnostics;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

static void Check(bool condition, string reason)
{
    if (!condition) throw new Exception(reason);
}

static void Git(string dir, params string[] args)
{
    var psi = new ProcessStartInfo("git") { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true };
    foreach (var arg in args) psi.ArgumentList.Add(arg);
    using var git = Process.Start(psi)!;
    git.WaitForExit();
    Check(git.ExitCode == 0, "Could not prepare a local Git fixture");
}

var root = Directory.CreateTempSubdirectory("Launcher custom origin ");
try
{
    Environment.SetEnvironmentVariable("GIT_ALLOW_PROTOCOL", "file");
    Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", "NUL");
    Environment.SetEnvironmentVariable("GIT_CONFIG_NOSYSTEM", "1");
    Environment.SetEnvironmentVariable("HOME", root.FullName);
    string Repo(string name)
    {
        var dir = root.CreateSubdirectory(name).FullName;
        Git(dir, "init", "-q", "-b", "main");
        File.WriteAllText(Path.Combine(dir, "runner.txt"), name);
        Git(dir, "add", "runner.txt");
        Git(dir, "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "-qm", name);
        return new Uri(dir).AbsoluteUri;
    }
    var old = Repo("old runner");
    var next = Repo("new runner");
    RunnerService.CustomRunnersRoot = root.CreateSubdirectory("launcher").FullName;
    var runners = new RunnerService();

    // Simulate the release marker independently of network access. The source checkout
    // remains available, but a release from the previous repository must never win.
    var slot = new RunnerProfile { Id = "custom", GitUrl = old };
    var releaseDir = Directory.CreateDirectory(RunnerService.ReleaseDir(slot)).FullName;
    var releaseExe = Path.Combine(releaseDir, "runner.exe");
    var releaseMarker = Path.Combine(releaseDir, ".al-release.txt");
    File.WriteAllText(releaseExe, "fixture");
    File.WriteAllText(releaseMarker, $"exe=runner.exe\nurl={old}\nactive=1");
    Check(RunnerService.InstallationMethodForUpdate(slot) == InstallationKind.GitHubRelease &&
        RunnerService.ExePath(slot) == releaseExe, "Update and Play disagree on the active release.");
    RunnerService.RefreshLocalHealth(slot, runners.IsInstalled(slot));
    Check(slot.HealthState == RunnerHealthState.Installed, "A custom release required a source checkout.");
    slot.HealthState = RunnerHealthState.NotInstalled;
    RunnerService.Linked[slot.Id] = releaseExe;
    RunnerService.RefreshLocalHealth(slot, runners.IsInstalled(slot));
    Check(slot.HealthState == RunnerHealthState.Installed, "A linked executable required a source checkout.");
    Check(!RunnerService.UsesRelease(slot) && await runners.CheckForUpdateAsync(slot) == UpdateStatus.NotChecked,
        "An external executable was treated as a managed release.");
    RunnerService.Linked.Remove(slot.Id);

    foreach (var id in new[] { "sandbar", "vodka", "vodka-rdna", "kovak", "hand-added" })
    {
        var linkedProfile = new RunnerProfile { Id = id };
        RunnerService.Linked[id] = releaseExe;
        Check(RunnerService.ExePath(linkedProfile) == releaseExe, $"{id} ignored a supported executable link.");
        Check(RunnerService.InstallationMethodForUpdate(linkedProfile) == null &&
            await runners.CheckForUpdateAsync(linkedProfile) == UpdateStatus.NotChecked &&
            await runners.CheckHealthAsync(linkedProfile) == RunnerHealthState.Installed,
            $"{id} should not update a linked executable from a managed checkout.");
        RunnerService.Linked.Remove(id);
    }

    // Older launchers could save a link for Bogdy even though Play always uses its package.
    var bogdy = new RunnerProfile { Id = "victory-bogdy" };
    RunnerService.Linked[bogdy.Id] = releaseExe;
    Check(RunnerService.LinkedExe(bogdy) == null, "A stale link disabled managed actions for Bogdy.");
    Check(RunnerService.InstallationMethodForUpdate(bogdy) == InstallationKind.BogdyPackage &&
        RunnerService.InstallationMethodForUpdate(bogdy)?.RequiresBuild() == false &&
        RunnerService.ExePath(bogdy) == BogdyPackage.ExePath,
        "An old link or source checkout must not decide whether the Bogdy package needs an update.");
    RunnerService.Linked.Remove(bogdy.Id);

    slot.GitUrl = next;
    Check(RunnerService.InstallationMethodForUpdate(slot) == InstallationKind.GitSource, "Reused an old repository's release.");
    slot.GitUrl = old;
    File.AppendAllText(releaseMarker, "\nactive=0");
    Check(RunnerService.InstallationMethodForUpdate(slot) == InstallationKind.GitSource, "A later build did not take precedence.");
    File.AppendAllText(releaseMarker, "\nactive=1");
    File.Delete(releaseExe);
    Check(RunnerService.InstallationMethodForUpdate(slot) == InstallationKind.GitSource, "Missing release executable was treated as active.");
    File.Delete(releaseMarker);

    RunnerService.VodkaInstallDir = root.CreateSubdirectory("vodka-release").FullName;
    var vodka = new RunnerProfile { Id = "vodka", Exe = "vodka.exe" };
    Check(RunnerService.SeparateDataRoot(slot) == null && RunnerService.SeparateModsFolder(slot) == null,
        "A custom slot inherited Vodka's data folders.");
    RunnerService.VodkaRoot = root.CreateSubdirectory("player-data").FullName;
    Check(RunnerService.SeparateDataRoot(vodka) == RunnerService.VodkaRoot &&
        RunnerService.SeparateModsFolder(vodka) == Path.Combine(RunnerService.VodkaInstallDir, "mods"),
        "Moving Vodka's saves also moved its mods.");
    RunnerService.VodkaRoot = "";
    Check(await runners.CheckForUpdateAsync(vodka) == UpdateStatus.NotInstalled, "Queried a source for uninstalled Vodka.");
    var windowsExe = new GitHubReleases.Asset("vodka-win-x64.exe", "https://example.invalid/runner.exe", 300);
    var archive = new GitHubReleases.Asset("vodka.ZIP", "https://example.invalid/runner.zip", 500);
    var mixed = new[] { windowsExe, archive };
    Check(GitHubReleases.PickAsset(mixed, "vodka", allowStandaloneExe: false) == archive,
        "An EXE hid the ZIP for a runner that can only install archives");
    Check(GitHubReleases.PickAsset(mixed, "vodka", allowStandaloneExe: true) == windowsExe,
        "Custom slots should still rank both EXE and ZIP candidates");
    Check(GitHubReleases.PickAsset([windowsExe], "vodka", allowStandaloneExe: false) == null,
        "Vodka accepted an EXE-only release");

    var zip = new GitHubReleases.Asset("windows.ZIP", "https://example.invalid/windows.zip", 1);
    var standalone = new GitHubReleases.Release("v2", false, new("runner.exe", "https://example.invalid/runner.exe", 1));
    GitHubReleases.Release[] releases = [new("v3", true, zip), standalone, new("v1", false, zip)];
    Check(RunnerService.FindLatestStableVodkaRelease(releases)?.Tag == "v1" && GitHubReleases.Latest(releases) == standalone,
        "Vodka and custom slots require different release filters.");
    var playerFile = Path.Combine(RunnerService.VodkaInstallDir, "player-data.txt");
    File.WriteAllText(playerFile, "fixture");
    using (var http = new System.Net.Http.HttpClient())
    {
        var messages = new List<string>();
        Check(!await runners.InstallReleaseAsync(vodka, standalone, http, messages.Add) &&
            messages.Any(line => line.Contains("Windows zip")) && File.Exists(playerFile),
            "Vodka accepted a standalone exe in the player data folder.");
    }
    File.WriteAllText(Path.Combine(RunnerService.VodkaInstallDir, "vodka.exe"), "fixture");
    Check(await runners.CheckHealthAsync(vodka) == RunnerHealthState.Installed &&
        await runners.CheckForUpdateAsync(vodka) == UpdateStatus.NotChecked,
        "Quick Play offered to install Vodka even though its executable was present without a release record.");
    File.WriteAllLines(Path.Combine(RunnerService.VodkaInstallDir, ".al-release.txt"),
        ["tag=v3", "exe=vodka.exe", "prerelease=1", "active=1"]);
    Check(await runners.CheckForUpdateAsync(vodka) == UpdateStatus.NotChecked,
        "An explicitly selected Vodka pre-release must not be compared with the stable channel.");

    foreach (var id in new[] { "vodka", "victory-bogdy", "darner" })
    {
        var profile = new RunnerProfile { Id = id };
        var messages = new List<string>();
        Check(!await runners.BuildSourceAsync(profile, new AppConfig(), messages.Add, useExistingSource: false)
            && messages.Count == 0 && !Directory.Exists(RunnerService.SourceDir(profile)),
            "A release-only runner attempted a source installation: " + id);
    }
    var log = new ConcurrentQueue<string>();
    foreach (var id in new[] { "custom", "custom2", "custom3" })
    {
        var profile = new RunnerProfile { Id = id, GitUrl = old, Name = "Fixture", Exe = "runner.exe", Branch = "main" };
        var dir = RunnerService.SourceDir(profile);
        Check(await runners.UpdateSourceAsync(profile, log.Enqueue), "New slot did not clone");
        Check(log.Any(line => line == "=== Checking Git ===") && !log.Any(line => line.Contains($"{profile.DisplayName}:")),
            "Update headings should not repeat the runner name");
        Check(await runners.UpdateSourceAsync(profile, log.Enqueue), "Matching origin was rejected");
        var source = Path.Combine(dir, "runner.txt");
        var marker = Path.Combine(dir, ".al-exe.txt");
        File.WriteAllText(source, "local edits");
        File.WriteAllText(marker, "previous.exe");
        File.WriteAllText(Path.Combine(dir, "previous.exe"), "inert text");
        RunnerService.Linked[profile.Id] = Path.Combine(dir, "previous.exe");
        Check(await runners.GetInstalledVersionAsync(profile) == "",
            "A linked executable inherited the revision of an existing checkout.");
        RunnerService.Linked.Remove(profile.Id);
        profile.GitUrl = next;
        log.Clear();
        Check(!await runners.UpdateSourceAsync(profile, log.Enqueue) && File.ReadAllText(source) == "local edits",
            "Updating the reused slot fetched the old origin or lost changes");
        Check(log.Any(line => line.Contains("origin") && line.Contains(dir)), "No recovery instructions for this slot");
        Check(!await runners.BuildAsync(profile, new AppConfig(), log.Enqueue) &&
            !log.Any(line => line.Contains("checking requirements", StringComparison.OrdinalIgnoreCase)),
            "Build did not stop before the prerequisites");
        Check(!await runners.InstallOrUpdateAsync(profile, new AppConfig(), log.Enqueue), "Install reused the old origin");
        Check(await runners.GetSourceVersionAsync(profile) == "" && await runners.GetInstalledVersionAsync(profile) == "",
            "The previous checkout is still displayed as the new runner");
        profile.HealthState = await runners.CheckHealthAsync(profile);
        Check(profile.HealthState == RunnerHealthState.NotInstalled, "The old build was marked current");
        Check(runners.IsInstalled(profile), "The old executable must still be present for the card refresh.");
        RunnerService.RefreshLocalHealth(profile, runners.IsInstalled(profile));
        Check(profile.HealthState == RunnerHealthState.NotInstalled, "Refreshing the card accepted a build from a different origin.");
        Check(await runners.CheckForUpdateAsync(profile) == UpdateStatus.NotInstalled, "Checked the wrong repository for updates");
        try
        {
            // Both game paths are absent. Even if the guard regresses, a process cannot start.
            await new LaunchService().Launch(profile, "", "", log.Enqueue);
            throw new Exception("Launch was not blocked");
        }
        catch (InvalidOperationException e) when (e.Message.Contains("origin")) { }
        Check(File.ReadAllText(marker) == "previous.exe" && File.ReadAllText(source) == "local edits",
            "Changed the previous checkout");

        profile.GitUrl = old;
        Check(await runners.GetInstalledVersionAsync(profile) != "", "Restoring the original URL did not work");
        profile.HealthState = await runners.CheckHealthAsync(profile);
        RunnerService.RefreshLocalHealth(profile, runners.IsInstalled(profile));
        Check(profile.HealthState == RunnerHealthState.UpToDate, "The card did not recover after restoring the original URL.");
        Git(dir, "remote", "set-url", "origin", "https://github.com/Example/Repo.git");
        profile.GitUrl = "https://github.com/example/repo/";
        Check(await runners.GetInstalledVersionAsync(profile) != "", "Equivalent GitHub URL rejected");
        profile.GitUrl = "https://github.com/different/repo";
        Check(await runners.GetInstalledVersionAsync(profile) == "", "Same repository name under a different account");
        Git(dir, "remote", "remove", "origin");
        Check(!await runners.UpdateSourceAsync(profile, log.Enqueue), "Accepted a missing origin");
        Directory.Move(dir, dir + ".kept");
        profile.GitUrl = next;
        Check(await runners.UpdateSourceAsync(profile, log.Enqueue) && File.ReadAllText(source) == "new runner"
            && !File.Exists(marker) && File.ReadAllText(Path.Combine(dir + ".kept", "runner.txt")) == "local edits",
            "A clean retry did not keep both repositories separate");
    }
    Console.WriteLine("All three custom slots passed origin, build, install, launch, version, health and recovery checks.");
}
finally { RunnerService.DeleteDirectorySafe(root.FullName); }
