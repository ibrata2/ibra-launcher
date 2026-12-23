// SPDX-License-Identifier: GPL-2.0-only
using System.IO.Compression;
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("runner-package-");
try
{
    var target = Path.Combine(root.FullName, "José 测试");
    const string runner = "bin/larp.exe";
    string Zip(params (string Name, string Text)[] entries)
    {
        var path = Path.Combine(root.FullName, Guid.NewGuid() + ".zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var entry in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(entry.Name, CompressionLevel.NoCompression).Open());
            writer.Write(entry.Text);
        }
        return path;
    }
    void Install(string path, Action<string>? prepare = null) => RunnerPackage.Install(path, target, runner,
        name => name.Replace('\\', '/').StartsWith("data/", StringComparison.OrdinalIgnoreCase), prepare);
    void Expect(string name, string text)
    {
        if (File.ReadAllText(Path.Combine(target, name)) != text) throw new Exception("Wrong contents: " + name);
    }
    void Reject(string zip, Action<string>? prepare = null)
    {
        try { Install(zip, prepare); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            if (e is RunnerPackage.RecoveryException) throw;
            if (Directory.EnumerateDirectories(root.FullName, ".launcher-*").Any()) throw new Exception("Staging folder left behind");
            return;
        }
        throw new Exception("Invalid install succeeded");
    }

    Reject(Zip(("notes", "no binary")));
    Reject(Zip((runner, "")));
    Reject(Zip(("a/" + runner, "one"), ("b/" + runner, "two")));
    if (Directory.Exists(target)) throw new Exception("A failed install created the target");
    var original = Zip(("notes", "outside wrapper"), ("version/bin/larp.exe", "old"),
        ("version/bin/z.dll", "old library"), ("version/data/slot", "progress"));
    Install(original);
    if (File.Exists(Path.Combine(target, "notes"))) throw new Exception("Unrelated file extracted");
    var update = Zip((runner, "updated"), ("bin/z.dll", "new library"), ("a/new", "new file"),
        (@"./data\slot", "reset"), ("data/next", "new default"));
    Reject(update, folder =>
    {
        if (folder == target) throw new Exception("Preparing the live tree");
        throw new IOException("Script preparation failed");
    });
    if (OperatingSystem.IsWindows())
    {
        using (File.Open(Path.Combine(target, "bin/z.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
            Reject(update);
    }
    Reject(Zip((runner, "new"), ("../file", "invalid")));
    Reject(Zip((runner, "new"), ("bin/../data/slot", "invalid")));
    Reject(Zip((runner, "new"), ("/data/slot", "absolute")));
    Reject(Zip((runner, "new"), ("a/file", "one"), ("a/./file", "two")));
    var damaged = Zip((runner, "new"), ("bin/z.dll", "damaged data"));
    var bytes = File.ReadAllBytes(damaged);
    var offset = bytes.AsSpan().IndexOf("damaged data"u8);
    if (offset < 0) throw new Exception("Fixture must store the file uncompressed");
    bytes[offset] ^= 1;
    File.WriteAllBytes(damaged, bytes);
    Reject(damaged);
    Expect(runner, "old");
    Expect("bin/z.dll", "old library");
    Expect("data/slot", "progress");
    if (Directory.Exists(Path.Combine(target, "a"))) throw new Exception("New directory left behind after rollback");
    Install(update);
    Expect(runner, "updated");
    Expect("bin/z.dll", "new library");
    Expect("data/slot", "progress");
    Expect("data/next", "new default");
    Expect("a/new", "new file");
    if (Directory.EnumerateDirectories(root.FullName, ".launcher-*").Any()) throw new Exception("Left staging files behind");
    if (OperatingSystem.IsWindows())
    {
        // A runner folder the player linked to another place: refused as it is, updated where it leads.
        var link = Path.Combine(root.FullName, "linked runner");
        using (var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
                   $"/c mklink /J \"{link}\" \"{target}\"") { RedirectStandardOutput = true, UseShellExecute = false })!)
            mklink.WaitForExit();
        try
        {
            try
            {
                RunnerPackage.Install(Zip((runner, "through link")), link, runner, _ => false);
                throw new Exception("Installed through a link");
            }
            catch (IOException) { }
            var real = RunnerPackage.ResolveLinks(link);
            if (!real.Equals(RunnerPackage.ResolveLinks(target), StringComparison.OrdinalIgnoreCase))
                throw new Exception("Link not followed: " + real);
            RunnerPackage.Install(Zip((runner, "through link")), real, runner, _ => false);
            Expect(runner, "through link");
        }
        finally { Directory.Delete(link); }
    }
    Console.WriteLine("Runner package, wrapper, checksum, locked-file rollback, player data, linked folder and retry checks passed.");
}
finally { root.Delete(recursive: true); }
