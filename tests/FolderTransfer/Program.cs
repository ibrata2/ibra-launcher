// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("runner-folder-tests-").FullName;
try
{
    var source = Directory.CreateDirectory(Path.Combine(root, "saves é")).FullName;
    var target = Path.Combine(root, "destination");
    string Slot(string folder) => Path.Combine(folder, "data", "slot.dat");
    var data = Directory.CreateDirectory(Path.Combine(source, "data")).FullName;
    Directory.CreateDirectory(Path.Combine(source, "empty"));
    File.WriteAllText(Slot(source), "player");
    var total = FolderTransfer.Measure(source);
    var quiet = new Report(_ => { });
    void Check(bool good)
    {
        if (!good) throw new Exception("Unexpected transfer result.");
    }
    void Reject(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        throw new Exception("Expected a move to be refused.");
    }

    Check(total == 6);
    Reject(() => FolderTransfer.Move(source, data, quiet, total, allowEmpty: true));
    Reject(() => FolderTransfer.Move(source, source, quiet, total));
    Reject(() => FolderTransfer.CopyThenRemove(source, target, new Report(_ => throw new IOException("Interrupted")), total));
    Check(!Directory.Exists(target) && File.ReadAllText(Slot(source)) == "player");
    var verified = false;
    Reject(() => FolderTransfer.CopyThenRemove(source, target, quiet, total, verifyCopy: staged =>
    {
        verified = File.ReadAllText(Slot(staged)) == "player" && File.Exists(Slot(source)) && !Directory.Exists(target);
        throw new IOException("Verification failed");
    }));
    Check(verified && !Directory.Exists(target) && File.ReadAllText(Slot(source)) == "player");
    var arriving = Path.Combine(source, "new.txt");
    Reject(() => FolderTransfer.CopyThenRemove(source, target, new Report(_ => File.WriteAllText(arriving, "new")), total));
    Check(!Directory.Exists(target) && File.ReadAllText(arriving) == "new" && File.ReadAllText(Slot(source)) == "player");

    var existing = Path.Combine(target, "other.txt");
    Reject(() => FolderTransfer.CopyThenRemove(source, target, new Report(_ =>
    {
        Directory.CreateDirectory(target);
        File.WriteAllText(existing, "other");
    }), total));
    Reject(() => FolderTransfer.Move(source, target, quiet, total));
    Reject(() => FolderTransfer.Move(source, target, quiet, total, allowEmpty: true));
    Check(File.ReadAllText(existing) == "other" && File.ReadAllText(Slot(source)) == "player");
    var link = Path.Combine(source, "linked");
    try { Directory.CreateSymbolicLink(link, target); }
    catch (UnauthorizedAccessException) { Console.WriteLine("Symbolic links unavailable."); }
    catch (IOException ex) when ((ex.HResult & 0xffff) == 1314) { Console.WriteLine("Symbolic links unavailable."); }
    if (Directory.Exists(link))
    {
        try
        {
            Reject(() => FolderTransfer.Measure(source));
            Reject(() => FolderTransfer.CopyThenRemove(source, Path.Combine(root, "copy"), quiet, total));
            Reject(() => FolderTransfer.Move(source, Path.Combine(link, "child"), quiet, total));
            Check(File.ReadAllText(existing) == "other");
        }
        finally { Directory.Delete(link); }
        Console.WriteLine("Linked source and destination checks passed.");
    }
    var destination = Directory.CreateDirectory(Path.Combine(root, "empty target")).FullName;
    var last = 0L;
    FolderTransfer.CopyThenRemove(source, destination, new Report(p => last = p.Done), FolderTransfer.Measure(source), true);
    Check(last == 9 && !Directory.Exists(source) && File.ReadAllText(Slot(destination)) == "player");
    Check(File.ReadAllText(Path.Combine(destination, "new.txt")) == "new" && Directory.Exists(Path.Combine(destination, "empty")));
    Check(!Directory.EnumerateDirectories(root, "*.partial").Any());
    FolderTransfer.Move(destination, source, quiet, last);
    Check(!Directory.Exists(destination) && File.ReadAllText(Slot(source)) == "player");

    // Windows lets the copy read a file that is locked for deletion. Keep the complete copy and report the original.
    using (File.Open(Slot(source), FileMode.Open, FileAccess.Read, FileShare.Read))
    {
        try
        {
            FolderTransfer.CopyThenRemove(source, destination, quiet, last);
            throw new Exception("Expected incomplete cleanup");
        }
        catch (FolderTransfer.LeftoverException) { }
    }
    Check(File.ReadAllText(Slot(destination)) == "player" && File.ReadAllText(Slot(source)) == "player");
    Check(File.ReadAllText(Path.Combine(destination, "new.txt")) == "new" && File.ReadAllText(existing) == "other");
    Console.WriteLine("Same-volume move and staged copy, cancellation, new source files, occupied destination, cleanup failure and empty directories passed.");

    // Git marks its object files read-only on Windows. Exercise the cross-drive path on one volume.
    var checkout = Path.Combine(root, "checkout");
    var moved = Path.Combine(root, "moved");
    var pack = Path.Combine(".git", "objects", "pack");
    Directory.CreateDirectory(Path.Combine(checkout, pack));
    string[] files = [Path.Combine(pack, "pack-a.idx"), Path.Combine(pack, "pack-a.pack"),
        Path.Combine(pack, "pack-a.rev"), "read-only.txt"];
    foreach (var name in files)
    {
        var file = new FileInfo(Path.Combine(checkout, name));
        File.WriteAllText(file.FullName, name);
        file.IsReadOnly = true;
    }
    bool Preserved(string dir) => files.All(name => new FileInfo(Path.Combine(dir, name)).IsReadOnly
        && File.ReadAllText(Path.Combine(dir, name)) == name);
    var bytes = FolderTransfer.Measure(checkout);
    Reject(() => FolderTransfer.CopyThenRemove(checkout, moved, new Report(p =>
    {
        if (p.Done == bytes) throw new IOException("Interrupted after copying Git objects.");
    }), bytes));
    Check(Preserved(checkout) && !Directory.Exists(moved) && !Directory.EnumerateDirectories(root, "*.partial").Any());
    FolderTransfer.CopyThenRemove(checkout, moved, quiet, bytes);
    Check(!Directory.Exists(checkout) && Preserved(moved));
    using (File.Open(Path.Combine(moved, "read-only.txt"), FileMode.Open, FileAccess.Read, FileShare.Read))
    {
        try
        {
            FolderTransfer.CopyThenRemove(moved, checkout, quiet, bytes);
            throw new Exception("Expected a warning for a locked read-only file.");
        }
        catch (FolderTransfer.LeftoverException ex) { Check(ex.Message.Contains(moved) && ex.Message.Contains(checkout)); }
    }
    Check(Preserved(checkout) && Preserved(moved));
    Console.WriteLine("Read-only Git packs and regular files, interrupted copy and genuine sharing violation passed.");

    // A new read-only file can have the same size and timestamp as the one we copied.
    var changing = Directory.CreateDirectory(Path.Combine(root, "changing")).FullName;
    var original = Path.Combine(changing, "a.rev");
    var copied = Path.Combine(root, "copied");
    var aside = Path.Combine(root, "aside.rev");
    File.WriteAllText(original, "old");
    new FileInfo(original).IsReadOnly = true;
    File.WriteAllText(Path.Combine(changing, "z"), "last");
    try
    {
        FolderTransfer.CopyThenRemove(changing, copied, new Report(p =>
        {
            if (p.Done != p.Total) return;
            File.Move(original, aside);
            File.WriteAllText(original, "new");
            File.SetLastWriteTimeUtc(original, File.GetLastWriteTimeUtc(aside));
            new FileInfo(original).IsReadOnly = true;
        }), FolderTransfer.Measure(changing));
        throw new Exception("Expected a warning for a replaced read-only file.");
    }
    catch (FolderTransfer.LeftoverException) { }
    Check(File.ReadAllText(original) == "new" && new FileInfo(original).IsReadOnly
        && File.ReadAllText(Path.Combine(copied, "a.rev")) == "old");
    Console.WriteLine("A read-only replacement with identical length and write time stayed untouched.");
}
finally { RunnerService.DeleteDirectorySafe(root); }

sealed class Report(Action<(long Done, long Total)> report) : IProgress<(long Done, long Total)>
{
    void IProgress<(long Done, long Total)>.Report((long Done, long Total) value) => report(value);
}
