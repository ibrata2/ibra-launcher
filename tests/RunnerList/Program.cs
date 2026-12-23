// SPDX-License-Identifier: GPL-2.0-only
using System.Text.Json;
using AmericasLauncher;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

using var resource = typeof(ConfigService).Assembly.GetManifestResourceStream("Data/runners.json")!;
using var reader = new StreamReader(resource);
var embedded = reader.ReadToEnd();
var shipped = ConfigService.ParseRunners(embedded) ?? throw new Exception("Invalid bundled runners.");
if (shipped.Any(profile => string.IsNullOrWhiteSpace(profile.Name) || profile.DisplayName != BuiltInRunners.Find(profile.Id)?.Title)
    || !shipped.SelectMany(profile => profile.Dependencies).Any(d => d.Name == "Git")
    || !shipped.SelectMany(profile => profile.Recommended.Values).SelectMany(profile => profile.Env).Any(e => e.Name.Length > 0))
    throw new Exception("Missing profile metadata or catalog title.");

RunnerRegistryChecks.Run(shipped);
await RunnerUpdateChecks.RunAsync();

var root = Directory.CreateTempSubdirectory("AmericasLauncher-runner-list-");
try
{
    InstallationMatcherChecks.Run(root.FullName, shipped);
    RunnerRegistryChecks.CheckReservedIds(root.FullName, embedded);
    LeonidaChecks.Run(root.FullName);
    var path = Path.Combine(root.FullName, "runners.json");
    // The launcher keeps personal additions while the bundled list matches the
    // saved .shipped file. The old Darner label must not force a list update.
    var editedList = Path.Combine(root.FullName, "personal.json");
    var personal = embedded.Insert(embedded.IndexOf('[') + 1, """
        {"id":"MyRunner","name":"My build"},
        {"name":"Changed CNF","id":"cnf-original"},
        """);
    File.WriteAllText(editedList, personal);
    var previous = embedded.ReplaceLineEndings(embedded.Contains("\r\n") ? "\n" : "\r\n");
    File.WriteAllText(editedList + ".shipped", previous);
    var kept = ConfigService.LoadRunnerList(editedList, embedded);
    RunnerIdMigration.Run(root.FullName, kept, []);
    var registry = new RunnerRegistry(kept);
    foreach (var (id, title) in new[] { ("MyRunner", "My build"), ("cnf-original", "Original CNF"), ("darner", "Darner") })
    {
        if (registry.FindProfile(id)?.DisplayName != title || registry.FindCard(id)?.Title != title
            || registry.DisplayName(id) != title)
            throw new Exception("List, card and log export disagree for " + id);
    }
    if (File.ReadAllText(editedList) != personal || File.Exists(editedList + ".bak")
        || File.ReadAllText(editedList + ".shipped") != previous)
        throw new Exception("An unchanged bundled list replaced an edited profile.");

    var oldList = Path.Combine(root.FullName, "legacy-runners.json");
    const string original = """[{"id":"nvidia","name":"My Darner","other":"keep"}]""";
    File.WriteAllText(oldList, original);
    var profiles = ConfigService.LoadRunnerList(oldList, """[{"id":"darner"}]""");
    RunnerIdMigration.Run(root.FullName, profiles, []);
    if (profiles.Single() is not { Id: "darner", Name: "My Darner", DisplayName: "Darner" }
        || File.ReadAllText(oldList) != original)
        throw new Exception("Reading an old runner list must preserve the file and profile edits.");

    const string both = """[{"id":"nvidia","name":"Old"},{"id":"darner","name":"Current"}]""";
    File.WriteAllText(oldList, both);
    profiles = ConfigService.LoadRunnerList(oldList, """[{"id":"darner"}]""");
    RunnerIdMigration.Run(root.FullName, profiles, []);
    if (profiles.Single().Name != "Current" || File.ReadAllText(oldList) != both)
        throw new Exception("A legacy alias must not trigger repair of a valid current profile.");

    foreach (var id in new[] { "nvidia", "darner" })
    {
        var legacy = $$"""[{"name":"Darner (Old Nvidia-VIctory)","id":"{{id}}"},{"name":"My slot","id":"custom2"}]""";
        var loaded = ConfigService.ParseRunners(legacy)!;
        RunnerIdMigration.Run(root.FullName, loaded, []);
        if (loaded[0] is not { Id: "darner", Name: "Darner (Old Nvidia-VIctory)", DisplayName: "Darner" }
            || loaded[1].Name != "My slot" || loaded[1].DisplayName != "Custom Runner 2")
            throw new Exception("Profile metadata leaked into a built-in title or was overwritten.");
    }

    var shortcutRoot = Directory.CreateDirectory(Path.Combine(root.FullName, "shortcuts")).FullName;
    var shortcutConfig = Path.Combine(shortcutRoot, "config.json");
    File.WriteAllText(shortcutConfig, """
        {"SteamRunnerId":"COMMUNITY","OneClickRunnerId":"Community","FavoriteRunnerIds":["Community"]}
        """);
    var shortcuts = new[] { "--play", "community", "-play", "larpcity", "/play", "NVIDIA" };
    var customProfiles = ConfigService.ParseRunners("""[{"id":"Community","name":"My build"},{"id":"nvidia"}]""")!;
    var startup = RunnerIdMigration.Run(shortcutRoot, customProfiles, shortcuts);
    if (startup.Config.SteamRunnerId != "Community" || startup.Config.OneClickRunnerId != "Community" ||
        startup.Config.FavoriteRunnerIds.Single() != "Community" || shortcuts is not ["--play", "Community", "-play", "cnf-community", "/play", "darner"])
        throw new Exception("Shortcuts and Steam must resolve an explicit profile before a CNF alias.");
    var legacyShortcut = new[] { "--play", "Community" };
    var withoutProfile = RunnerIdMigration.Run(shortcutRoot, [], legacyShortcut);
    if (legacyShortcut[1] != "cnf-community" || withoutProfile.Config.SteamRunnerId != "cnf-community")
        throw new Exception("The legacy Community shortcut must work when no profile claims it.");

    var optionsPath = Path.Combine(root.FullName, "launch-options.json");
    const string oldOptions = """{"runners":{"nvidia":{"extraArgs":"--test","env":{"GPU":"nvidia"},"future":43}}}""";
    File.WriteAllText(optionsPath, oldOptions);
    RunnerIdMigration.Run(root.FullName, [], []);
    if (LaunchOptionsStore.Load(optionsPath).Get("darner")?.ExtraArgs != "--test")
        throw new Exception("The old Darner launch options were lost.");
    using (var doc = JsonDocument.Parse(File.ReadAllText(optionsPath)))
    {
        var migrated = doc.RootElement.GetProperty("runners");
        if (migrated.TryGetProperty("nvidia", out _) || migrated.GetProperty("darner").GetProperty("future").GetInt32() != 43
            || migrated.GetProperty("darner").GetProperty("env").GetProperty("GPU").GetString() != "nvidia")
            throw new Exception("Saving Darner launch options must keep the Nvidia GPU setting.");
    }
    var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    File.SetLastWriteTimeUtc(optionsPath, stamp);
    RunnerIdMigration.Run(root.FullName, [], []);
    if (File.GetLastWriteTimeUtc(optionsPath) != stamp)
        throw new Exception("Unchanged launch options were rewritten.");

    File.WriteAllText(optionsPath, """
        {"runners":{"cnf:original":{"extraArgs":"--legacy"},"cnf-amd":{"extraArgs":"--new"},
                    "cnf:amd":{"extraArgs":"--old"},"amd":{"extraArgs":"--custom"}}}
        """);
    RunnerIdMigration.Run(root.FullName, [], []);
    var options = LaunchOptionsStore.Load(optionsPath);
    if (options.Get("cnf-original")?.ExtraArgs != "--legacy" || options.Get("cnf-amd")?.ExtraArgs != "--new"
        || options.Get("amd")?.ExtraArgs != "--custom" || options.Get("cnf:amd") != null)
        throw new Exception("Runner options were lost or merged with an unrelated profile.");

    if (options.Save(optionsPath) != null || File.ReadAllText(optionsPath).Contains("cnf:") ||
        LaunchOptionsStore.Load(optionsPath).Get("cnf-original")?.ExtraArgs != "--legacy")
        throw new Exception("Saving launch options reintroduced legacy keys.");

    // A readable file can be locked against replacement. Both the first load
    // and the merge before a later save must still use the migrated IDs.
    foreach (var clear in new[] { false, true })
    {
        File.WriteAllText(optionsPath, oldOptions);
        LaunchOptionsStore locked;
        using (File.Open(optionsPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            locked = RunnerIdMigration.Run(root.FullName, [], []).LaunchOptions;
            if (File.ReadAllText(optionsPath) != oldOptions || locked.Get("darner")?.Env["GPU"] != "nvidia")
                throw new Exception("A locked options file must still supply Darner settings.");
        }

        var darner = locked.Get("darner")!;
        darner.ExtraArgs = "--changed";
        locked.Set("darner", clear ? new() : darner);
        if (locked.Save(optionsPath) != null) throw new Exception("Options could not be saved after unlocking.");
        var saved = LaunchOptionsStore.Load(optionsPath).Get("darner");
        if (clear ? saved != null : saved?.ExtraArgs != "--changed" || saved.Env["GPU"] != "nvidia")
            throw new Exception("An edit lost settings or a cleared legacy entry reappeared.");
    }

    const string bundled = """[{"id":"custom2","exe":"victory.exe"}]""";
    const string edited = """[{"id":"custom2","exe":"larp.exe","launchArgs":"--personal"},{"id":"extra"}]""";
    const string next = """[{"id":"custom2","exe":"next.exe"}]""";
    File.WriteAllText(path + ".bak", "older backup");
    File.WriteAllText(path, edited);
    foreach (var marker in new[] { null, bundled, "broken" })
    {
        if (marker != null) File.WriteAllText(path + ".shipped", marker);
        var list = ConfigService.LoadRunnerList(path, bundled);
        if (list.Count != 2 || list[0].Exe != "larp.exe" || list[0].LaunchArgs != "--personal"
            || list[1].Id != "extra" || File.ReadAllText(path) != edited || File.ReadAllText(path + ".shipped") != bundled)
            throw new Exception("First startup or a damaged marker lost custom runner settings.");
    }

    using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        if (ConfigService.LoadRunnerList(path, bundled).Single().Exe != "victory.exe")
            throw new Exception("Cannot start while the list is locked.");
    if (File.ReadAllText(path) != edited || ConfigService.LoadRunnerList(path, "[]").Count != 2)
        throw new Exception("An unreadable list or bad resource lost custom runner settings.");

    if (ConfigService.LoadRunnerList(path, next).Single().Exe != "next.exe"
        || !Directory.GetFiles(root.FullName, "*.bak").Any(file => File.ReadAllText(file) == edited))
        throw new Exception("An actual list update must keep a copy of the edited list.");
    foreach (var invalid in new[] { "{}", "[]", "[null]", """[{"id":"x"},{"id":"X"}]""" })
    {
        File.WriteAllText(path, invalid);
        if (ConfigService.LoadRunnerList(path, next).Single().Exe != "next.exe"
            || File.ReadAllText(path) != next || File.ReadAllText(path + ".bak") != "older backup")
            throw new Exception("Repair failed or replaced a previous backup.");
    }
    Console.WriteLine("Runner list startup, marker, backup and repair checks passed.");
}
finally { root.Delete(recursive: true); }

// Keep one source pending while another fails. The other results must still appear immediately.
var pending = new TaskCompletionSource<UpdateStatus>();
var progress = new List<int>();
var batch = RunnerUpdateCheck.RunAsync([
    new("Slow", () => pending.Task),
    new("Offline", () => throw new HttpRequestException()),
    new("Current", () => Task.FromResult(RunnerUpdateCheck.CompareTags("v2", "V2"))),
    new("Manual", () => Task.FromResult(RunnerUpdateCheck.CompareTags("unknown", "v2")))
], progress.Add);
if (batch.IsCompleted || !progress.SequenceEqual([1, 2, 3]))
    throw new Exception("A slow runner blocked the other checks.");
pending.SetResult(RunnerUpdateCheck.CompareTags("v1", "v2"));
var results = await batch;
if (!results.SequenceEqual(new[]
    {
        ("Slow", UpdateStatus.UpdateAvailable), ("Offline", UpdateStatus.Unknown),
        ("Current", UpdateStatus.UpToDate), ("Manual", UpdateStatus.NotChecked)
    }) || !progress.SequenceEqual([1, 2, 3, 4]))
    throw new Exception("Incorrect per-runner results or progress after a failed check.");
Console.WriteLine("Parallel runner update and partial failure checks passed.");

// The newest matching prerelease is only a fallback. A stable release for another GPU cannot replace it.
using var releases = JsonDocument.Parse("""
    [
      {"prerelease":true, "assets":[{"name":"new-windows-amd-FULL.zip","browser_download_url":"amd-preview"}]},
      {"prerelease":true, "assets":[{"name":"old-windows-amd-FULL.zip","browser_download_url":"amd-old"}]},
      {"prerelease":true, "assets":[{"name":"new-windows-FULL.zip","browser_download_url":"preview"}]},
      {"prerelease":false,"assets":[{"name":"old-windows-FULL.zip","browser_download_url":"stable"}]}
    ]
    """);
var runner = CnfRunner.Community;
if (MainWindow.SelectCommunityRelease(releases.RootElement, runner, "Windows-Nvidia").Url != "stable")
    throw new Exception("A prerelease was chosen instead of an available stable build.");
if (MainWindow.SelectCommunityRelease(releases.RootElement, runner, "Windows-AMD").Url != "amd-preview")
    throw new Exception("The latest prerelease for the selected GPU should be used as a fallback.");
Console.WriteLine("Community release channel and platform checks passed.");

foreach (var variant in Enum.GetValues<CnfRunner>())
{
    var (site, repository) = variant switch
    {
        CnfRunner.Original => ("https://git.gtahub.st", "recklessfish/CNF-Larp"),
        CnfRunner.Community => ("https://git.larpcity.xyz", "larpcity/larp"),
        CnfRunner.Amd => ("https://git.gtahub.st", "github/iceboerg00--larp-amd"),
        CnfRunner.Gimzzy => ("https://git.gtahub.st", "gimzzy/GimzzyLarp"),
        _ => throw new Exception($"Missing repository check for {variant}.")
    };
    if (MainWindow.CnfReleasesUrl(variant) != $"{site}/{repository}/releases"
        || MainWindow.CnfApiUrl(variant) != $"{site}/api/v1/repos/{repository}")
        throw new Exception($"{variant} links to the wrong releases page or update feed.");
}
Console.WriteLine("CNF release links passed.");
