// SPDX-License-Identifier: GPL-2.0-only
using System.IO.Compression;
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("foxhound-package-test-");
try
{
    var target = Path.Combine(root.FullName, "custom é");
    string MakeZip(params (string Path, string Contents)[] files)
    {
        var path = Path.Combine(root.FullName, Guid.NewGuid() + ".zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var file in files)
        {
            using var writer = new StreamWriter(zip.CreateEntry(file.Path).Open());
            writer.Write(file.Contents);
        }
        return path;
    }
    static void Expect(string path, string expected)
    {
        if (File.ReadAllText(path) != expected) throw new Exception("Unexpected contents: " + path);
    }
    static void Reject(Action update)
    {
        try { update(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { return; }
        throw new Exception("Invalid update accepted");
    }

    var initial = MakeZip(("release/Foxhound.exe", "old"), ("release/lib/a.txt", "old library"));
    var update = MakeZip(("Foxhound.exe", "new"), ("lib/a.txt", "library"), ("lib/z.txt", "last"));
    foreach (var suffix in new[] { ".new", ".old" })
    {
        Directory.CreateDirectory(target + suffix);
        File.WriteAllText(Path.Combine(target + suffix, "mine.txt"), suffix);
    }
    FoxHoundPackage.Install(initial, target);
    var exe = Path.Combine(target, "Foxhound.exe");
    var library = Path.Combine(target, "lib", "a.txt");
    var last = Path.Combine(target, "lib", "z.txt");
    var note = Path.Combine(target, "lib", "notes.txt");
    Expect(exe, "old");
    Expect(library, "old library");
    File.WriteAllText(note, "untouched");
    File.WriteAllText(last, "locked");
    using (File.Open(last, FileMode.Open, FileAccess.Read, FileShare.None))
        Reject(() => FoxHoundPackage.Install(update, target));
    Expect(exe, "old");
    Expect(library, "old library");
    Expect(last, "locked");
    Expect(note, "untouched");
    FoxHoundPackage.Install(update, target);
    Expect(exe, "new");
    Expect(library, "library");
    Expect(last, "last");
    Expect(note, "untouched");
    Reject(() => FoxHoundPackage.Install(MakeZip(("readme.txt", "missing exe")), target));
    Reject(() => FoxHoundPackage.Install(MakeZip(("a/Foxhound.exe", "a"), ("b/Foxhound.exe", "b")), target));
    Expect(exe, "new");
    var occupied = Directory.CreateDirectory(Path.Combine(root.FullName, "shared")).FullName;
    File.WriteAllText(Path.Combine(occupied, "game.exe"), "not the runner");
    Reject(() => FoxHoundPackage.Install(initial, occupied));
    Expect(Path.Combine(occupied, "game.exe"), "not the runner");
    File.WriteAllText(Path.Combine(occupied, "Foxhound.exe"), "old");
    Reject(() => FoxHoundPackage.Install(initial, occupied, Path.Combine(occupied, "game.exe")));
    Expect(Path.Combine(occupied, "Foxhound.exe"), "old");
    var retained = Path.Combine(root.FullName, "retained");
    var slot = Path.Combine(Directory.CreateDirectory(Path.Combine(retained, "data")).FullName, "slot");
    File.WriteAllText(slot, "progress");
    FoxHoundPackage.Install(initial, retained);
    Reject(() => FoxHoundPackage.Install(MakeZip(("Foxhound.exe", "new"), ("data/slot", "reset")), retained));
    Expect(Path.Combine(retained, "Foxhound.exe"), "old");
    Expect(slot, "progress");
    foreach (var suffix in new[] { ".old", ".new" })
        Expect(Path.Combine(target + suffix, "mine.txt"), suffix);
    if (Directory.EnumerateDirectories(root.FullName, "*.tmp").Any()) throw new Exception("Staging folder left behind");
    Console.WriteLine("FoxHound wrapped and flat packages, locked file rollback, unrelated files, ambiguous ZIP and occupied folder passed.");
}
finally { root.Delete(recursive: true); }
