// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Models;
using AmericasLauncher.Services;
using System.Collections.Concurrent;
using System.Diagnostics;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var root = Directory.CreateTempSubdirectory("Launcher checkout-");
try
{
    // Only local, disposable Git repositories. No downloads, third-party scripts or build commands.
    Environment.SetEnvironmentVariable("GIT_ALLOW_PROTOCOL", "file");
    Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", "NUL");
    Environment.SetEnvironmentVariable("GIT_CONFIG_NOSYSTEM", "1");
    Environment.SetEnvironmentVariable("HOME", root.FullName);
    var origin = root.CreateSubdirectory("source").FullName;
    void Git(params string[] words)
    {
        var psi = new ProcessStartInfo("git") { WorkingDirectory = origin, UseShellExecute = false, CreateNoWindow = true };
        foreach (var word in words) psi.ArgumentList.Add(word);
        using var process = Process.Start(psi)!;
        process.WaitForExit();
        Check(process.ExitCode == 0, "Fixture preparation failed");
    }
    void Commit(string value)
    {
        File.WriteAllText(Path.Combine(origin, "example.txt"), value);
        Git("add", "example.txt");
        Git("-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "-qm", value);
    }
    Git("init", "-q", "-b", "main");
    Commit("first");

    var service = new RunnerService();
    RunnerService.CustomRunnersRoot = root.CreateSubdirectory("runner folders").FullName;
    var runner = new RunnerProfile { Id = "fixture", Name = "Fixture", Branch = "main", GitUrl = new Uri(origin).AbsoluteUri };
    var folder = RunnerService.SourceDir(runner);
    var log = new ConcurrentQueue<string>();
    Task<bool> Update() => service.UpdateSourceAsync(runner, log.Enqueue);
    var occupied = Directory.CreateDirectory(folder);
    var keep = Path.Combine(folder, "personal.txt");
    File.WriteAllText(keep, "keep");
    Check(!await Update() && File.ReadAllText(keep) == "keep" && !RunnerService.HasSource(runner),
        "An occupied non-Git folder was replaced");
    Check(!await service.UpdateVodkaSourceAsync(runner, VodkaSource.Stable, log.Enqueue)
        && File.ReadAllText(keep) == "keep", "Channel update did not stop at the occupied folder");
    File.Delete(keep);
    runner.Branch = "missing-branch";
    Check(!await Update() && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any(),
        "Failed download changed an empty destination");
    Check(!Directory.EnumerateDirectories(occupied.Parent!.FullName, "*.partial").Any(), "Partial clone was left behind");
    runner.Branch = "main";
    Check(await Update() && RunnerService.HasSource(runner), "Could not retry into an empty directory");
    var file = Path.Combine(folder, "example.txt");
    Check(File.ReadAllText(file) == "first", "Wrong first revision");
    File.WriteAllText(file, "user edit");
    Commit("second");
    Check(!await Update() && File.ReadAllText(file) == "user edit", "Conflicting change overwrote local edits");
    File.WriteAllText(file, "first");
    File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-1));
    Check(await Update() && File.ReadAllText(file) == "second", "Clean checkout did not update: " + string.Join("\n", log));
    File.WriteAllText(file, "staged change");
    Git("-C", folder, "add", "example.txt");
    Check(!await Update() && File.ReadAllText(file) == "staged change", "Staged change was lost");
    Git("-C", folder, "diff", "--quiet", "--", "example.txt");

    // A manually selected destination can be a link even when the folder itself looks empty.
    runner.Id = "linked";
    var other = root.CreateSubdirectory("other");
    DirectoryInfo? link = null;
    try { link = (DirectoryInfo)Directory.CreateSymbolicLink(RunnerService.SourceDir(runner), other.FullName); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    { Console.WriteLine("Directory links unavailable on this machine."); }
    if (link != null)
    {
        Check(!await Update() && link.LinkTarget != null && !other.EnumerateFileSystemInfos().Any(), "Followed a linked target");
        link.Delete();
        Console.WriteLine("Linked checkout check passed.");
    }
    runner.Id = "retry";
    Check(await Update() && File.ReadAllText(Path.Combine(RunnerService.SourceDir(runner), "example.txt")) == "second",
        "A new checkout did not complete");
    // Old releases need a local matrix -> mtx edit. The newer release changes the same lines.
    const string shader = "shaders/replace/example.compute.hlsl";
    const string oldText = "ByteAddressBuffer matrix = buffer;\nuint n = matrix.Load(0);\n";
    const string newText = "ByteAddressBuffer matrix_buf = buffer;\nuint n = matrix_buf.Load(0);\n";
    Directory.CreateDirectory(Path.Combine(origin, "shaders", "replace"));
    File.WriteAllText(Path.Combine(origin, shader), oldText);
    Git("add", shader);
    Commit("old shader");
    Git("tag", "v1");
    runner.Id = "vodka";
    Task<bool> Version(string tag) => service.UpdateVodkaSourceAsync(runner, VodkaSource.Version, log.Enqueue, version: tag);
    Check(await Version("v1"), "Could not check out the old release");
    var vodka = RunnerService.SourceDir(runner);
    var local = Path.Combine(vodka, shader);
    var downloaded = File.ReadAllBytes(local);
    using (VodkaShaderFix.ApplyForBuild(vodka, log.Enqueue))
        Check(!File.ReadAllBytes(local).SequenceEqual(downloaded), "The build's rename is missing while building");
    Check(File.ReadAllBytes(local).SequenceEqual(downloaded), "The build left the shader modified");
    using (VodkaShaderFix.ApplyForBuild(vodka, log.Enqueue))
        File.WriteAllText(local, "edited during the build");
    Check(File.ReadAllText(local) == "edited during the build", "Restoring overwrote a later edit");
    File.WriteAllBytes(local, downloaded);
    Check(VodkaShaderFix.Apply(vodka, log.Enqueue) == 1, "Build did not patch the shader");
    File.WriteAllText(Path.Combine(origin, shader), newText);
    Git("add", shader);
    Commit("new shader");
    Git("tag", "v2");

    var patched = File.ReadAllText(local);
    Check(await Version("v1") && File.ReadAllText(local) == patched, "Same version undid the build fix");
    Git("-C", vodka, "add", shader);
    Check(!await Version("v2") && File.ReadAllText(local) == patched, "Staged shader was lost");
    Git("-C", vodka, "diff", "--quiet", "--", shader);
    Git("-C", vodka, "restore", "--staged", "--", shader);
    File.AppendAllText(local, "// local edit\n");
    Check(!await Version("v2") && File.ReadAllText(local) == patched + "// local edit\n", "Overwrote an edited shader");
    File.WriteAllText(local, patched);
    var unrelated = Path.Combine(vodka, "personal.txt");
    File.WriteAllText(unrelated, "keep");
    Check(await Version("v2") && File.ReadAllText(local) == newText, "Build's rename blocked the update: " + string.Join("\n", log));
    Check(File.ReadAllText(unrelated) == "keep", "Update removed an unrelated file");
    // Any other local change that blocks an update: asked once; "no" leaves it, "yes" saves a copy and updates.
    File.WriteAllText(Path.Combine(origin, shader), "float4 third;\n");
    Git("add", shader);
    File.WriteAllText(Path.Combine(origin, "added.txt"), "from the runner");
    Git("add", "added.txt");
    Commit("third");
    Git("tag", "v3");
    var added = Path.Combine(vodka, "added.txt");
    File.WriteAllText(local, "my own edit\n");
    File.WriteAllText(added, "my own file");
    var asked = new List<string>();
    var answer = false;
    service.ConfirmReplaceLocalChanges = (_, files) => { asked.AddRange(files); return answer; };
    Check(!await Version("v3") && File.ReadAllText(local) == "my own edit\n" && File.ReadAllText(added) == "my own file",
        "A declined replacement changed the files");
    Check(asked.Order().SequenceEqual(new[] { "added.txt", shader }), "Wrong files named: " + string.Join(", ", asked));
    answer = true;
    Check(await Version("v3") && File.ReadAllText(local) == "float4 third;\n" && File.ReadAllText(added) == "from the runner",
        "Confirmed update failed: " + string.Join("\n", log));
    var saved = Directory.GetDirectories(Path.GetFullPath(Path.Combine(vodka, "..", "..", "source-backups"))).Single();
    Check(File.ReadAllText(Path.Combine(saved, shader)) == "my own edit\n"
        && File.ReadAllText(Path.Combine(saved, "added.txt")) == "my own file", "The copy of the changed files is missing");
    Check(File.ReadAllText(unrelated) == "keep", "Replacing files removed an unrelated file");
    // A checkout Git calls "dubious" (owned by Administrators after an elevated run) still works for the launcher.
    Environment.SetEnvironmentVariable("GIT_TEST_ASSUME_DIFFERENT_OWNER", "1");
    try
    {
        var head = await ProcessRunner.RunAndCaptureAsync("git", "rev-parse HEAD", vodka);
        Check(head.Trim().Length == 40, "A checkout with another owner was refused");
    }
    finally { Environment.SetEnvironmentVariable("GIT_TEST_ASSUME_DIFFERENT_OWNER", null); }
    Console.WriteLine("Occupied, failed, retried, edited, updated, new checkout, ownership and Vodka shader checks passed.");
}
finally
{
    RunnerService.DeleteDirectorySafe(root.FullName);
}
