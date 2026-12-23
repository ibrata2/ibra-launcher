// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("runner-cleanup-").FullName;
var build = Path.Combine(root, "runner");
string Make(string relative)
{
    var path = Path.Combine(build, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, relative);
    return path;
}
try
{
    var retained = new[] { "bin/player/Saves/current", "bin/Mods/plugin.dll", "data/settings",
        "SAVES.old/slot", "profiles/saves.replaced.123/slot", "bin/saves.profiles/slot",
        "Backups/old.zip", "saves.local.zip", "slot.sav", "nested/previous.bak",
        "nested/settings/game.json", "options.ini", "nested/last-choice.txt" };
    foreach (var name in retained) Make(name);
    var exe = Make("bin/runner.exe");
    var cache = Make("cache/build/file");
    File.SetAttributes(cache, FileAttributes.ReadOnly);
    var normal = Make("data-build/release.dll");
    var external = Directory.CreateDirectory(Path.Combine(root, "elsewhere")).FullName;
    var marker = Path.Combine(external, "untouched");
    File.WriteAllText(marker, "player");
    var missing = Path.Combine(external, "missing");
    if (!RunnerCleanup.OverlapsPlayerCopy(external, [external])
        || !RunnerCleanup.OverlapsPlayerCopy(root, [external])
        || !RunnerCleanup.OverlapsPlayerCopy(marker, [external])
        || !RunnerCleanup.OverlapsPlayerCopy(external, [missing])
        || !RunnerCleanup.OverlapsPlayerCopy(external.ToUpperInvariant(), [external])
        || RunnerCleanup.OverlapsPlayerCopy(external + "-other", [external])
        || RunnerCleanup.OverlapsPlayerCopy(build, [external]))
        throw new Exception("Wrong linked-folder boundary.");
    var link = Path.Combine(build, "link");
    try { Directory.CreateSymbolicLink(link, external); }
    catch (UnauthorizedAccessException) { Console.WriteLine("Link creation unavailable."); }
    catch (IOException) { Console.WriteLine("Link creation unavailable."); }
    if (Directory.Exists(link))
    {
        if (!RunnerCleanup.OverlapsPlayerCopy(external, [link])
            || !RunnerCleanup.OverlapsPlayerCopy(marker, [link])
            || !RunnerCleanup.OverlapsPlayerCopy(external, [Path.Combine(link, "missing")]))
            throw new Exception("Linked-folder alias bypassed protection.");
        try { RunnerCleanup.RemoveBuild(link); throw new Exception("Linked root accepted."); }
        catch (IOException) { }
    }
    RunnerCleanup.RemoveBuild(build);
    RunnerCleanup.RemoveBuild(build);
    foreach (var name in retained)
        if (File.ReadAllText(Path.Combine(build, name)) != name) throw new Exception(name);
    if (File.Exists(exe) || File.Exists(cache) || File.Exists(normal) || File.ReadAllText(marker) != "player")
        throw new Exception("Wrong files removed.");
    var empty = Directory.CreateDirectory(Path.Combine(root, "plain")).FullName;
    File.WriteAllText(Path.Combine(empty, "build.exe"), "build");
    RunnerCleanup.RemoveBuild(empty);
    if (Directory.Exists(empty)) throw new Exception("Empty build folder was kept.");
    Console.WriteLine("Runner cleanup checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}
