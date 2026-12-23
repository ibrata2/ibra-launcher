// SPDX-License-Identifier: GPL-2.0-only
using System.Buffers.Binary;
using AmericasLauncher.Services;

static void Check(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
    Console.WriteLine("Passed " + description);
}

var folder = Directory.CreateTempSubdirectory("sdk-metadata-");
var path = Path.Combine(folder.FullName, "fixture.bin");
try
{
    Check(AgilityVersion.Read(path) == null, "missing file");
    // A minimal metadata fixture. No code, entry point or real runner is needed.
    var data = new byte[0x600];
    void Word(int at, ushort n) => BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at), n);
    void Field(int at, int n) => BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at), n);
    int? Read()
    {
        File.WriteAllBytes(path, data);
        return AgilityVersion.Read(path);
    }

    Word(0, 0x5a4d);
    Field(0x3c, 0x80);
    Field(0x80, 0x4550);
    Word(0x84, 0x8664);
    Word(0x86, 2);
    Word(0x94, 240);
    const int optional = 0x98;
    Word(optional, 0x20b);
    Field(optional + 32, 0x1000);
    Field(optional + 36, 0x200);
    Field(optional + 56, 0x3000);
    Field(optional + 60, 0x200);
    Field(optional + 108, 16);
    Field(optional + 112, 0x1000);
    Field(optional + 116, 0x100);
    const int sections = optional + 240;
    for (int i = 0; i < 2; i++)
    {
        var s = sections + 40 * i;
        Field(s + 8, 0x400);
        Field(s + 12, (i + 1) * 0x1000);
        Field(s + 16, 0x200);
        Field(s + 20, (i + 1) * 0x200);
    }
    Field(0x214, 2);
    Field(0x218, 2);
    Field(0x21c, 0x1040);
    Field(0x220, 0x1050);
    Field(0x224, 0x1060);
    Field(0x240, 0x2000);
    Field(0x244, 0x2004);
    Field(0x250, 0x1070);
    Field(0x254, 0x1090);
    Word(0x260, 1);
    Word(0x262, 0);
    "D3D12SDKPath"u8.CopyTo(data.AsSpan(0x270));
    "D3D12SDKVersion"u8.CopyTo(data.AsSpan(0x290));
    Field(0x400, 614);
    Check(Read() == 614, "runner SDK, second name, nonmatching ordinal and different section");
    Field(0x400, 620);
    Check(Read() == 620, "pinned SDK");
    using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        Check(AgilityVersion.Read(path) == null, "locked file");
    using (var output = File.OpenWrite(path)) output.SetLength(16 * 1024 * 1024);
    var start = GC.GetAllocatedBytesForCurrentThread();
    var result = AgilityVersion.Read(path);
    var allocated = GC.GetAllocatedBytesForCurrentThread() - start;
    Check(result == 620 && allocated < 1024 * 1024, $"large file ({allocated} allocated bytes)");
    data[0x29f] = (byte)'X';
    Check(Read() == null, "longer name with the same prefix");
    data[0x29f] = 0;
    Word(0x262, 2);
    Check(Read() == null, "ordinal outside the table");
    Word(0x262, 0);
    Field(0x240, 0x1070);
    Check(Read() == null, "forwarded symbol");
    Field(0x240, 0x21fe);
    Check(Read() == null, "field straddles end of raw data");
    Field(0x240, 0x2000);
    Field(0x218, int.MaxValue);
    Check(Read() == null, "impossible name count");
    Field(0x218, 2);
    Word(optional, 0x10b);
    Check(Read() == null, "not PE32+");
    Word(optional, 0x20b);
    Field(optional + 112, 0);
    Check(Read() == null, "no export directory");
    Field(optional + 112, 0x1000);
    foreach (var length in new[] { 0, 2, 63, 130, 300, 511, 540, 659, 1027 })
    {
        File.WriteAllBytes(path, data[..length]);
        Check(AgilityVersion.Read(path) == null, $"short file ({length} bytes)");
    }
}
finally
{
    File.Delete(path);
    folder.Delete();
}
