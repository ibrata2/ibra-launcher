// SPDX-License-Identifier: GPL-2.0-only
using System.IO.Compression;
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("save-checksum-");
try
{
    using var bytes = new MemoryStream();
    using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
    {
        using (var file = zip.CreateEntry("saves/slot", CompressionLevel.NoCompression).Open())
            file.Write("current progress"u8);
        using (var file = zip.CreateEntry("saves/large").Open())
            file.Write(new byte[178000]);
        zip.CreateEntry("saves/empty");
    }
    var data = bytes.ToArray();
    var buffer = new byte[81920];
    using (var good = new ZipArchive(new MemoryStream(data)))
    {
        foreach (var entry in good.Entries)
            VerifiedZip.Extract(entry, Path.Combine(root.FullName, entry.FullName), buffer);
        if (File.ReadAllText(Path.Combine(root.FullName, "saves/slot")) != "current progress"
            || new FileInfo(Path.Combine(root.FullName, "saves/large")).Length != 178000
            || new FileInfo(Path.Combine(root.FullName, "saves/empty")).Length != 0)
            throw new Exception("Valid save failed to extract.");
    }
    var offset = data.AsSpan().IndexOf("current progress"u8);
    if (offset < 0) throw new Exception("Expected a stored ZIP entry");
    data[offset] ^= 1;
    using var damaged = new ZipArchive(new MemoryStream(data));
    try
    {
        VerifiedZip.Extract(damaged.Entries[0], Path.Combine(root.FullName, "bad"), buffer);
        throw new Exception("Accepted an altered file with the original size.");
    }
    catch (InvalidDataException) { }
    Console.WriteLine("Stored, compressed, empty and damaged ZIP entries passed.");
}
finally { root.Delete(recursive: true); }
