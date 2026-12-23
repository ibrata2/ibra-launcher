// SPDX-License-Identifier: GPL-2.0-only
using System.Text.Json;
using AmericasLauncher.Services;

var root = Path.Combine(Path.GetTempPath(), "AmericasLauncher-ConfigSave-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);

try
{
    var configPath = Path.Combine(root, "config.json");
    var backupPath = configPath + ".bak";

    // 1. Fresh write creates config.json without a backup, and a second write populates config.json.bak.
    ConfigService.WriteAtomically(configPath, backupPath, """{"v":1}""");
    Assert(File.ReadAllText(configPath) == """{"v":1}""", "first write");
    Assert(!File.Exists(backupPath), "no backup on first write");

    ConfigService.WriteAtomically(configPath, backupPath, """{"v":2}""");
    Assert(File.ReadAllText(configPath) == """{"v":2}""", "second write");
    Assert(File.ReadAllText(backupPath) == """{"v":1}""", "backup holds previous version");

    // 2. A brief transient read lock on config.json (blocking ReplaceFileW) recovers within the retry window.
    var release = new ManualResetEventSlim(false);
    var locked = new ManualResetEventSlim(false);
    var holder = Task.Run(() =>
    {
        using var fs = new FileStream(configPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        locked.Set();
        release.Wait();
    });
    locked.Wait();
    var releaseLater = Task.Run(async () =>
    {
        await Task.Delay(60);
        release.Set();
    });
    ConfigService.WriteAtomically(configPath, backupPath, """{"v":3}""");
    Task.WaitAll(holder, releaseLater);
    Assert(File.ReadAllText(configPath) == """{"v":3}""", "recovered after transient lock");
    Assert(File.ReadAllText(backupPath) == """{"v":2}""", "backup preserved after retry");

    // 3. A persistent lock on config.json.bak forces File.Replace to fail, but the Move fallback still commits config.json.
    using (var bakLock = new FileStream(backupPath, FileMode.Open, FileAccess.Read, FileShare.Read))
    {
        ConfigService.WriteAtomically(configPath, backupPath, """{"v":4}""");
    }
    Assert(File.ReadAllText(configPath) == """{"v":4}""", "committed via fallback when backup is locked");

    // Windows can allow writes while denying the rename needed by Replace and Move.
    using (File.Open(configPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        ConfigService.WriteAtomically(configPath, backupPath, """{"v":5}""");
    Assert(File.ReadAllText(configPath) == """{"v":5}""", "saved in place while renames were blocked");
    Assert(File.ReadAllText(backupPath) == """{"v":4}""", "preserved the previous file before writing in place");

    // Temp files are always cleaned up.
    var temps = Directory.GetFiles(root, "*.tmp");
    Assert(temps.Length == 0, $"leftover temp files: {temps.Length}");

    File.WriteAllText(configPath, """
        {
          "NvidiaFolder": "D:\\Darner", "NvidiaTag": "v1",
          "SelectedRunnerId": "nvidia", "OneClickRunnerId": "nvidia", "SteamRunnerId": "nvidia",
          "FavoriteRunnerIds": ["vodka", "nvidia"], "SeenNewTags": ["runner:nvidia"],
          "PlayTime": {"nvidia": {"Seconds": 123}}, "GameStarts": {"nvidia": 3},
          "RunnerGpu": {"vodka": "nvidia"}, "ConsoleMode": {"nvidia": "s", "darner": "x"}
        }
        """);
    var config = RunnerIdMigration.Run(root, [], []).Config;
    Assert(config.DarnerFolder == @"D:\Darner" && config.DarnerTag == "v1", "Darner install");
    Assert(config.SelectedRunnerId == "darner" && config.OneClickRunnerId == "darner" && config.SteamRunnerId == "darner",
        "Darner selections");
    Assert(config.FavoriteRunnerIds is ["vodka", "darner"] && config.SeenNewTags is ["runner:darner"], "Darner cards");
    Assert(config.PlayTime["darner"].Seconds == 123 && config.GameStarts["darner"] == 3, "Darner history");
    Assert(config.RunnerGpu["vodka"] == "nvidia" && config.ConsoleMode["darner"] == "x", "GPU and existing values preserved");
    var saved = JsonSerializer.Serialize(config);
    Assert(!saved.Contains("NvidiaFolder") && !saved.Contains("NvidiaTag") && saved.Contains("DarnerFolder"),
        "write only the new Darner fields");
    CheckRunnerIds(configPath, backupPath);
    CheckStartupMigration(configPath, backupPath);
    CheckModRecords(root);
    Console.WriteLine("Config save, recovery, runner ID migration and mod records passed.");
}
finally
{
    try { Directory.Delete(root, recursive: true); } catch { }
}

static void Assert(bool ok, string message)
{
    if (!ok) throw new Exception("Check failed: " + message);
}

static void CheckRunnerIds(string path, string backup)
{
    const string legacy = """
        {
          "SelectedRunnerId":"cnf:original", "OneClickRunnerId":"CNF:AMD", "SteamRunnerId":"larpcity",
          "CnfSelected":"Community", "CnfConfigurePending":["Original","cnf-original","Amd","Gimzzy"],
          "FavoriteRunnerIds":["cnf:lmb","vodka","CNF:AMD","lmb","cnf-amd","custom","cnf:future"],
          "SeenNewTags":["larp","runner:cnf:original","runner:cnf-original","runner:cnf:lmb"],
          "DismissedFirstLaunchNotices":["cnf:community","CNF-COMMUNITY"],
          "GameStarts":{"cnf:community":2,"cnf-community":1,"cnf:lmb":5,"amd":9},
          "PlayTime":{
            "cnf:amd":{"Seconds":100,"Name":"Recent","LastPlayed":"2026-03-04"},
            "cnf-amd":{"Seconds":35,"Name":"Older","LastPlayed":"2026-02-01"},
            "cnf-original":{"Seconds":13,"Name":"Current","LastPlayed":"2026-03-01"},
            "cnf:original":{"Seconds":2,"Name":"Old"},
            "cnf:gimzzy":{"Seconds":30}, "amd":{"Seconds":42}
          },
          "ConsoleMode":{"cnf:amd":"s","cnf-amd":"x","amd":"off"},
          "Resolution":{"cnf-amd":"new","cnf:amd":"stale"},
          "LinkedRunners":{"cnf:community":"D:\\cnf\\larp.exe"},
          "InstalledVersions":{"cnf:original":"abc"}, "SeriesS":{"cnf:amd":true},
          "RunnerGpu":{"cnf:amd":"nvidia","amd":"amd","community":"nvidia"},
          "AddedCustomRunners":["Custom2","CUSTOM","custom2"],"CustomRunnerNames":{"Custom":"cnf:amd"},
          "AutoSaveInstalled":{"CNF":"save1","Community CNF-Larp":"save2","Larp-AMD":"save3",
                               "Gimzzy":"save4","VIctory":"save5","Larp More Better":"save6","Vodka-RDNA":"save7"},
          "WorldSmithInstalled":{"Community":"v2","AMD":"v3","VIctory - Bogdy":"v4","Darner":"v5"},
          "AchievementsInstalled":{"AMD":"v1","LMB":"v2","MiniXS":"v3"},
          "RadioInstalled":{"Larpcity (Community)":"v2","Original CNF":"v1","Larp More Better":"v3"},
          "VimpRunner":"Larp-AMD", "CnfCommunityPlatform":"Windows-Nvidia"
        }
        """;
    File.WriteAllText(path, legacy);
    var config = ConfigService.TryRead(path) ?? throw new Exception("Legacy config was rejected.");
    Assert(config.SelectedRunnerId == "cnf:original", "raw config loader must not run a second migration");
    Assert(RunnerIdMigration.Apply(config), "legacy config must be migrated");
    Assert(!RunnerIdMigration.Apply(config), "migration is idempotent");
    Assert(File.ReadAllText(path) == legacy, "reading must not overwrite the old config");
    Assert(config.SelectedRunnerId == "cnf-original" && config.OneClickRunnerId == "cnf-amd"
        && config.SteamRunnerId == "cnf-community", "selection, Quick Play and Steam");
    Assert(config.CnfSelected == "cnf-community" &&
        config.CnfConfigurePending is ["cnf-original", "cnf-amd", "cnf-gimzzy"], "pending CNF setup");
    Assert(config.FavoriteRunnerIds is ["lmb", "vodka", "cnf-amd", "custom", "cnf:future"], "star order and duplicates");
    Assert(config.SeenNewTags is ["larp","runner:cnf-original","runner:lmb"] &&
        config.DismissedFirstLaunchNotices is ["cnf-community"], "notice state");
    Assert(config.GameStarts.Count == 3 && config.GameStarts["cnf-community"] == 3 &&
        config.GameStarts["lmb"] == 5 && config.GameStarts["amd"] == 9, "game starts");
    Assert(config.PlayTime.Count == 4 && config.PlayTime["cnf-amd"] is { Seconds: 135, Name: "Recent" }
        && config.PlayTime["cnf-amd"].LastPlayed == new DateTime(2026, 3, 4)
        && config.PlayTime["cnf-original"] is { Seconds: 15, Name: "Current" }
        && config.PlayTime["cnf-gimzzy"].Seconds == 30 && config.PlayTime["amd"].Seconds == 42,
        "both play histories and newest name must survive either key order");
    Assert(config.ConsoleMode.Count == 2 && config.ConsoleMode["cnf-amd"] == "x" &&
        config.Resolution.Count == 1 && config.Resolution["cnf-amd"] == "new", "explicit canonical settings win");
    Assert(config.LinkedRunners["cnf-community"] == @"D:\cnf\larp.exe" && config.SeriesS["cnf-amd"]
        && config.InstalledVersions["cnf-original"] == "abc", "runner dictionaries");
    Assert(config.RunnerGpu["cnf-amd"] == "nvidia" && config.RunnerGpu["amd"] == "amd" &&
        config.RunnerGpu["community"] == "nvidia" && config.CnfCommunityPlatform == "Windows-Nvidia"
        && config.AddedCustomRunners is ["custom2","custom"] && config.CustomRunnerNames["custom"] == "cnf:amd",
        "only migrate IDs, preserve the order of slots and their custom names");
    var saves = config.AutoSaveInstalled;
    Assert(saves["cnf-original"] == "save1" && saves["cnf-community"] == "save2" && saves["cnf-amd"] == "save3"
        && saves["cnf-gimzzy"] == "save4" && saves["victory"] == "save5" && saves["lmb"] == "save6"
        && saves["vodka-rdna"] == "save7", "Auto Save labels");
    Assert(config.WorldSmithInstalled["cnf-community"] == "v2" && config.WorldSmithInstalled["cnf-amd"] == "v3"
        && config.WorldSmithInstalled["victory-bogdy"] == "v4" && config.WorldSmithInstalled["darner"] == "v5"
        && config.AchievementsInstalled["cnf-amd"] == "v1" && config.AchievementsInstalled["lmb"] == "v2"
        && config.AchievementsInstalled["minixs"] == "v3" && config.RadioInstalled["cnf-community"] == "v2"
        && config.RadioInstalled["cnf-original"] == "v1" && config.RadioInstalled["lmb"] == "v3"
        && config.VimpRunner == "cnf-amd", "mod installation state");

    var saved = JsonSerializer.Serialize(config);
    ConfigService.WriteAtomically(path, backup, saved);
    Assert(File.ReadAllText(backup) == legacy, "lost original config backup");
    foreach (var file in new[] { path, backup })
    {
        var loaded = ConfigService.TryRead(file)!;
        RunnerIdMigration.Apply(loaded);
        Assert(JsonSerializer.Serialize(loaded) == saved, "non-idempotent migration on " + file);
    }
}

static void CheckModRecords(string root)
{
    var tagsPath = Path.Combine(root, "vicex-installs.txt");
    var filesPath = Path.Combine(root, "vicex-files.txt");
    var gpsPath = Path.Combine(root, "x3gps-installs.txt");
    var mods = Directory.CreateDirectory(Path.Combine(root, "mods")).FullName;
    var source = Directory.CreateDirectory(Path.Combine(root, "download")).FullName;
    var plugin = Path.Combine(mods, "plugin.dll");
    var other = Path.Combine(mods, "other.dll");
    var viceX = new ViceXService(root);
    var gps = new X3GpsService(root);

    // These are the tab-separated records shared by installed and portable launchers.
    const string tags = "larpcity\tv1\nvodka\tv3\nmalformed";
    const string files = "larpcity\tplugin.dll\nlarpcity\tsecond.dll\nvodka\tother.dll";
    File.WriteAllText(tagsPath, tags);
    File.WriteAllText(filesPath, files);
    File.WriteAllText(gpsPath, tags);
    RunnerIdMigration.Run(root, [], []);
    foreach (var installed in new[] { viceX.Installed(), gps.Installed() })
        Assert(installed.Count == 2 && installed["cnf-community"] == "v1" && installed["vodka"] == "v3",
            "The Mods page must see runner IDs.");
    Assert(File.ReadAllText(tagsPath) == tags && File.ReadAllText(filesPath) == files &&
        File.ReadAllText(gpsPath) == tags && !File.Exists(filesPath + ".bak"), "Startup changed shared mod records.");

    CheckViceX();
    CheckViceXUninstallLists();
    CheckX3Gps();

    void CheckViceX()
    {
        File.WriteAllText(other, "player");
        File.WriteAllText(plugin, "old");
        File.WriteAllText(Path.Combine(mods, "second.dll"), "old");
        File.WriteAllText(Path.Combine(source, "plugin.dll"), "new");
        foreach (var locked in new[] { filesPath, tagsPath })
        {
            using var holder = File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read);
            ExpectBlocked(() => viceX.RemoveFrom("cnf-community", mods, _ => { }));
            ExpectBlocked(() => viceX.InstallFor("cnf-community", mods, source, "v2", _ => { }));
            Assert(File.ReadAllText(plugin) == "old" && File.ReadAllText(tagsPath) == tags &&
                File.ReadAllText(filesPath) == files, "A locked ViceX record allowed a partial change.");
        }

        Assert(viceX.RemoveFrom("cnf-community", mods, _ => { }) == 2 && !File.Exists(plugin)
            && !File.Exists(Path.Combine(mods, "second.dll")) && File.ReadAllText(other) == "player",
            "ViceX must remove exactly the files recorded under larpcity.");
        foreach (var tag in new[] { "v1", "v2" })
        {
            viceX.InstallFor("cnf-community", mods, source, tag, _ => { });
            Assert(File.ReadAllLines(tagsPath) is ["vodka\tv3", "malformed", var row] && row == "larpcity\t" + tag &&
                File.ReadAllLines(filesPath) is ["vodka\tother.dll", "larpcity\tplugin.dll"] &&
                viceX.Installed()["cnf-community"] == tag, "ViceX wrote incompatible keys or damaged unrelated rows.");
        }
        viceX.RemoveFrom("cnf-community", mods, _ => { });
        Assert(new ViceXService(root).Installed().Single().Key == "vodka" && File.ReadAllLines(filesPath) is ["vodka\tother.dll"],
            "A removed ViceX installation returned.");
    }

    void CheckViceXUninstallLists()
    {
        // The player has replaced a file from the old installation. Only the
        // list matching the active version is safe to remove.
        foreach (var legacyFirst in new[] { true, false })
        {
            File.WriteAllText(plugin, "current");
            File.WriteAllText(tagsPath, legacyFirst ? "nvidia\tv1\ndarner\tv2" : "darner\tv2\nnvidia\tv1");
            File.WriteAllText(filesPath, "nvidia\tother.dll\nDARNER\tplugin.dll");
            Assert(viceX.Installed()["darner"] == "v2" && viceX.RemoveFrom("darner", mods, _ => { }) == 1
                && !File.Exists(plugin) && File.ReadAllText(other) == "player" && viceX.Installed().Count == 0
                && File.ReadAllText(filesPath) == "", "ViceX merged current and obsolete uninstall lists.");
        }
        File.WriteAllText(tagsPath, "darner\tv2");
        File.WriteAllText(filesPath, "nvidia\tother.dll");
        ExpectBlocked(() => viceX.RemoveFrom("darner", mods, _ => { }));
        Assert(File.ReadAllText(other) == "player" && viceX.Installed()["darner"] == "v2", "Missing list used another build's files.");
    }

    void CheckX3Gps()
    {
        var installedDll = Path.Combine(mods, X3GpsService.Dll);
        var download = Path.Combine(source, X3GpsService.Dll);
        File.WriteAllText(installedDll, "old");
        File.WriteAllText(download, "new");
        using (File.Open(gpsPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            ExpectBlocked(() => gps.RemoveFrom("cnf-community", mods, _ => { }));
            ExpectBlocked(() => gps.InstallFor("cnf-community", mods, download, "v2"));
        }
        Assert(File.ReadAllText(gpsPath) == tags && File.ReadAllText(installedDll) == "old", "Modified a blocked x3GPS install.");
        gps.InstallFor("cnf-community", mods, download, "v2");
        Assert(File.ReadAllText(installedDll) == "new" && gps.Installed()["cnf-community"] == "v2"
            && File.ReadAllLines(gpsPath) is ["vodka\tv3", "malformed", "larpcity\tv2"], "x3GPS broke older readers on update.");
        gps.RemoveFrom("cnf-community", mods, _ => { });
        Assert(!File.Exists(installedDll) && new X3GpsService(root).Installed().Single().Key == "vodka", "x3GPS removal after retry.");
    }

    static void ExpectBlocked(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        throw new Exception("Allowed a change with locked or incomplete installation records.");
    }
}

static void CheckStartupMigration(string path, string backup)
{
    const string legacy = """
        {
          "SelectedRunnerId":"NVIDIA", "NvidiaTag":"old", "DarnerTag":"new", "NvidiaFolder":"D:\\darner",
          "ConsoleMode":{"nvidia":"s","DARNER":"x"}, "RunnerGpu":{"nvidia":"nvidia"},
          "GameStarts":{"darner":2,"nvidia":3}, "PlayTime":{"nvidia":{"Seconds":10},"darner":{"Seconds":2,"future":7}},
          "SeenNewTags":["larp","vodka","runner:vodka","runner:vodka-rdna","vodkardna","gimzzy",
                         "runner:cnf:gimzzy","runner:gimzzy","runner:MyBuild","vodkasettings","launch"],
          "FavoriteRunnerIds":["cnf:lmb","lmb","nvidia"], "Unrelated":{"nvidia":"nvidia"}
        }
        """;
    File.WriteAllText(path, legacy);
    var root = Path.GetDirectoryName(path)!;
    var args = new[] { "--play", "NVIDIA", "--console", "x" };
    var first = RunnerIdMigration.Run(root, [], args).Config;
    Assert(args is ["--play", "darner", "--console", "x"], "shortcut converted on entry");
    Assert(first.SelectedRunnerId == "darner" && first.DarnerTag == "new" && first.DarnerFolder == @"D:\darner"
        && first.GameStarts["darner"] == 5 && first.PlayTime["darner"].Seconds == 12, "first startup");
    Assert(first.SeenNewTags is ["larp", "runner:vodka", "runner:vodka-rdna", "runner:cnf-gimzzy",
        "runner:gimzzy", "runner:MyBuild", "vodkasettings", "launch"],
        "merge legacy runner badges without renaming custom profiles or launcher sections");
    Assert(File.ReadAllText(backup) == legacy, "preserve pre-migration config");
    using var doc = JsonDocument.Parse(File.ReadAllText(path));
    var json = doc.RootElement;
    Assert(json.GetProperty("SelectedRunnerId").GetString() == "darner"
        && !json.TryGetProperty("NvidiaTag", out _) && !json.TryGetProperty("NvidiaFolder", out _)
        && json.GetProperty("ConsoleMode").GetProperty("darner").GetString() == "x"
        && !json.GetProperty("GameStarts").TryGetProperty("nvidia", out _)
        && json.GetProperty("PlayTime").GetProperty("darner").GetProperty("future").GetInt32() == 7
        && json.GetProperty("RunnerGpu").GetProperty("darner").GetString() == "nvidia"
        && json.GetProperty("Unrelated").GetProperty("nvidia").GetString() == "nvidia",
        "startup writes only migrated settings and keeps unknown fields");

    var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    File.SetLastWriteTimeUtc(path, stamp);
    var again = RunnerIdMigration.Run(root, [], []).Config;
    Assert(again.GameStarts["darner"] == 5 && again.PlayTime["darner"].Seconds == 12
        && again.SeenNewTags.SequenceEqual(first.SeenNewTags)
        && File.GetLastWriteTimeUtc(path) == stamp && File.ReadAllText(backup) == legacy,
        "an up-to-date file must not be rewritten or counted twice");

    var original = File.ReadAllText(path);
    File.WriteAllText(path, legacy);
    RunnerIdMigration.SaveConfig(path, again, original);
    Assert(File.ReadAllText(path) == legacy, "a newer edit must survive a pending migration");
    using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        Assert(RunnerIdMigration.Run(root, [], []).Config.SelectedRunnerId == "darner", "read-only migration works in memory");
    Assert(File.ReadAllText(path) == legacy && !File.Exists(path + ".corrupt"), "write failure is not corruption");
    File.WriteAllText(path, "{");
    Assert(RunnerIdMigration.Run(root, [], []).Config.GameStarts["darner"] == 5 && File.ReadAllText(backup) == legacy
        && File.ReadAllText(path + ".corrupt") == "{", "recovery migrates old IDs without modifying the backup");
}
