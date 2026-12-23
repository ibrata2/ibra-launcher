// SPDX-License-Identifier: GPL-3.0-only
using AmericasLauncher.Services;

var temp = Directory.CreateTempSubdirectory("LarpAchievements-");
try
{
    var data = Path.Combine(temp.FullName, "my data é");
    LarpAchievements.Library Read() => LarpAchievements.Read(data);
    string Fixture(string title, string contents)
    {
        var folder = Directory.CreateDirectory(Path.Combine(data, title));
        var file = Path.Combine(folder.FullName, "achievements.txt");
        File.WriteAllText(file, contents);
        return file;
    }
    void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Console.WriteLine(message);
    }
    Check(Read() is { Titles.Count: 0, Incomplete: false } && !Directory.Exists(data), "Missing data folder stays missing.");
    Fixture("not hex!", "8 50");
    Fixture("ABC", "7 40");
    var original = Fixture("7952987A", "\uFEFF# header\r\n1\t40\r\n \t 0 0\n1 100\n1 99\n4294967295 80\n8 237\n");
    var bytes = File.ReadAllBytes(original);
    var stamp = File.GetLastWriteTimeUtc(original);
    Directory.CreateDirectory(Path.Combine(data, "1234ABCD"));
    var library = Read();
    Check(!library.Incomplete && library.Titles.Single().Entries.SequenceEqual(new LarpAchievements.Entry[]
        { new(0, 0), new(1, 100), new(8, 100), new(uint.MaxValue, 80) }), "Title filter, header, whitespace, ID limits, duplicate maximum and runner clamp.");
    var other = Fixture("00000001", "# title 2\nnot a number\n1 11\n1 -1\n2 50%\n3 4 5\n4294967296 8\n12 30\0\n");
    library = Read();
    var first = library.Titles.First();
    Check(first.Id == "00000001" && first.Incomplete && first.Entries.Single() == new LarpAchievements.Entry(1, 11)
        && library.Titles.Last().Entries.Count == 4, "Malformed rows do not cross title boundaries.");
    File.WriteAllText(other, "invalid");
    Check(Read().Titles.First() is { Incomplete: true, Entries.Count: 0 }, "All-invalid data is distinguished from no progress.");
    File.WriteAllText(other, "# no progress\n");
    Check(Read().Titles.First() is { Incomplete: false, Entries.Count: 0 }, "Header-only file has no progress.");
    using (File.Open(other, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        Check(Read() is { Incomplete: true, Titles.Count: 1 }, "Locked file does not hide another title.");
    File.WriteAllBytes(other, [0x80, 0xff, 0xfe]);
    Check(Read() is { Incomplete: true, Titles.Count: 1 }, "Bad UTF-8 is ignored.");
    File.WriteAllText(other, "4 50\n" + new string(' ', 65536));
    Check(Read().Titles.First() is { Incomplete: true, Entries.Count: 0 }, "Oversized files are not partially counted.");
    File.WriteAllLines(other, Enumerable.Range(0, 1025).Select(i => $"{i} 10").Append("5 100"));
    var capped = Read().Titles.First();
    Check(capped.Incomplete && capped.Entries.Count == 1024 && capped.Entries[5].Percent == 100, "Bounded unique IDs still accept updates.");
    var outside = Directory.CreateDirectory(Path.Combine(temp.FullName, "outside"));
    File.WriteAllText(Path.Combine(outside.FullName, "achievements.txt"), "4 99");
    var link = Path.Combine(data, "12345678");
    var alias = Path.Combine(temp.FullName, "alias");
    var linkFile = Path.Combine(data, "1234ABCD", "achievements.txt");
    try
    {
        Directory.CreateSymbolicLink(link, outside.FullName);
        Directory.CreateSymbolicLink(alias, data);
        File.CreateSymbolicLink(linkFile, original);
        Check(Read() is { Incomplete: true, Titles.Count: 2 } &&
              LarpAchievements.Read(alias) is { Incomplete: true, Titles.Count: 0 }, "Linked titles, files and data directories refused.");
    }
    catch (Exception ex) when (ex is UnauthorizedAccessException || (ex is IOException && (ex.HResult & 0xffff) == 1314))
    {
        Console.WriteLine("Symbolic links unavailable.");
    }
    finally
    {
        if (File.Exists(linkFile)) File.Delete(linkFile);
        if (Directory.Exists(link)) Directory.Delete(link);
        if (Directory.Exists(alias)) Directory.Delete(alias);
    }
    using var cancel = new CancellationTokenSource();
    cancel.Cancel();
    try { LarpAchievements.Read(data, cancel.Token); throw new Exception("Expected cancellation."); }
    catch (OperationCanceledException) { Console.WriteLine("Cancellation observed."); }
    for (int i = 10; i < 90; ++i) Fixture(i.ToString("X8"), "10 90");
    Check(Read() is { Incomplete: true, Titles.Count: 64 }, "Directory scan is bounded.");
    Check(File.ReadAllBytes(original).SequenceEqual(bytes) && File.GetLastWriteTimeUtc(original) == stamp, "Original file untouched.");
}
finally { temp.Delete(recursive: true); }
