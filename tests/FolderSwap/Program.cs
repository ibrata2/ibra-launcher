// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("folder-restore-");
try
{
    string Make(string name, string value)
    {
        var path = Directory.CreateDirectory(Path.Combine(root.FullName, name)).FullName;
        File.WriteAllText(Path.Combine(path, "slot"), value);
        return path;
    }
    static void Expect(string path, string value)
    {
        if (File.ReadAllText(Path.Combine(path, "slot")) != value) throw new Exception("Unexpected contents at " + path);
    }
    var current = Make("saves", "current");
    var incoming = Make("saves.old", "incoming");
    var previous = Make("saves.replaced", "previous");
    foreach (var locked in new[] { current, incoming, previous })
    {
        using (File.Open(Path.Combine(locked, "slot"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try
            {
                FolderSwap.Replace(incoming, current, ".replaced", keepAside: true);
                throw new Exception("A locked folder moved: " + locked);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        Expect(current, "current");
        Expect(incoming, "incoming");
        Expect(previous, "previous");
    }
    FolderSwap.Replace(incoming, current, ".replaced", keepAside: true);
    Expect(current, "incoming");
    Expect(previous, "current");
    var next = Make("staged", "next");
    FolderSwap.Replace(next, current, ".replaced", keepAside: false);
    Expect(current, "next");
    Expect(previous, "current");
    if (root.EnumerateDirectories().Count() != 2) throw new Exception("Unexpected recovery folder");
    Console.WriteLine("All three locked folders, rollback, retry and temporary swaps passed.");
}
finally { root.Delete(recursive: true); }
