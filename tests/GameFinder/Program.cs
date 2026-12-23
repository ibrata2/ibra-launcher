// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("launcher-game-");
try
{
    // Just enough of a PE image for its header: DOS stub, "PE", COFF header, optional header with its magic.
    byte[] Image(ushort magic, ushort machine)
    {
        var optional = magic == 0x20B ? 240 : 224;
        var bytes = new byte[0x40 + 24 + optional];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        BitConverter.GetBytes(0x40).CopyTo(bytes, 0x3C);
        "PE"u8.CopyTo(bytes.AsSpan(0x40));
        BitConverter.GetBytes(machine).CopyTo(bytes, 0x44);
        BitConverter.GetBytes((ushort)optional).CopyTo(bytes, 0x54);
        BitConverter.GetBytes(magic).CopyTo(bytes, 0x58);
        return bytes;
    }

    string Put(byte[] content, params string[] parts)
    {
        var file = Path.Combine(parts.Prepend(root.FullName).Append(GameFinder.ExeName).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content);
        return file;
    }

    void Check(bool condition, string what)
    {
        if (!condition) throw new Exception("Failed: " + what);
    }

    var game = Put(Image(0x20B, 0x8664), "Games", "CRU Games", "Title", "game");
    Put(Image(0x10B, 0x14C), "Games", "thirty-two");
    Put("inert"u8.ToArray(), "Games", "placeholder");
    Put(Image(0x20B, 0x8664), "Windows", "nope");

    var found = GameFinder.Search(new[] { root.FullName }, CancellationToken.None);
    Check(found.Count == 1 && found[0] == game, "only the real 64-bit game, not under Windows");
    Check(GameFinder.ExeIn(Path.Combine(root.FullName, "Games", "CRU Games", "Title")) == game, "picking the folder above game");
    Check(GameFinder.ExeIn(Path.GetDirectoryName(game)!) == game, "picking the game folder");
    Check(GameFinder.ExeIn(Path.Combine(root.FullName, "Games", "thirty-two")) == null, "a 32-bit file is not the game");

    var second = Put(Image(0x20B, 0x8664), "other");
    found = GameFinder.Search(new[] { root.FullName }, CancellationToken.None);
    Check(found.Count == 2 && found[0] == second, "two copies, the nearest first");

    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    Check(GameFinder.Search(new[] { root.FullName }, cancelled.Token).Count == 0, "a cancelled search");
    Console.WriteLine("Game finder checks passed.");
}
finally
{
    root.Delete(recursive: true);
}
