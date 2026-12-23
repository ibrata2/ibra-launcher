// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("launcher-paths-");
try
{
    var folder = root.CreateSubdirectory("João 游戏").FullName;
    var sub = Directory.CreateDirectory(Path.Combine(folder, "Bin")).FullName;
    var other = root.CreateSubdirectory("João 游戏 backup").FullName;
    var exe = Path.Combine(folder, "game.exe");
    var child = Path.Combine(sub, "game.EXE");
    var sibling = Path.Combine(other, "game.exe");
    var wrong = Path.Combine(folder, "game.txt");
    foreach (var file in new[] { exe, child, sibling, wrong }) File.WriteAllText(file, "inert");

    void Check(string dir, string file, bool valid)
    {
        var result = GamePaths.Problem(dir, file);
        if ((result == null) != valid) throw new Exception($"Unexpected result for {dir} and {file}: {result}");
    }

    Check(folder, exe, true);
    Check(folder, child, true);
    Check(folder + Path.DirectorySeparatorChar, child, true);
    Check(folder, Path.Combine(sub, "..", "game.exe"), true);
    Check("", "", false);
    Check(folder, "", false);
    Check("", exe, false);
    Check(folder, wrong, false);
    Check(folder, "game.exe", false);
    Check(folder, "bad\0.exe", false);
    Check(folder, sibling, false);
    Check(folder, Path.Combine(folder, "..", Path.GetFileName(other), "game.exe"), false);
    Check(folder, exe + ".exe", false);
    Check(folder + " missing", exe, false);
    if (OperatingSystem.IsWindows()) Check(folder.ToUpperInvariant() + "/", child, true);
    // Just enough of a PE image for its header: DOS stub, "PE", COFF header, optional header with its magic.
    byte[] Image(ushort magic)
    {
        var optional = magic == 0x20B ? 240 : 224;
        var bytes = new byte[0x40 + 24 + optional];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        BitConverter.GetBytes(0x40).CopyTo(bytes, 0x3C);
        "PE"u8.CopyTo(bytes.AsSpan(0x40));
        BitConverter.GetBytes((ushort)(magic == 0x20B ? 0x8664 : 0x14C)).CopyTo(bytes, 0x44);
        BitConverter.GetBytes((ushort)optional).CopyTo(bytes, 0x54);
        BitConverter.GetBytes(magic).CopyTo(bytes, 0x58);
        return bytes;
    }

    var tool = Path.Combine(folder, "setup.exe");
    var game = Path.Combine(folder, "game_scarlett_master.exe");
    File.WriteAllBytes(tool, Image(0x10B));
    File.WriteAllBytes(game, Image(0x20B));
    Check(folder, game, true);
    var dotSegmentGame = Path.Combine(folder, ".", Path.GetFileName(game));
    var selections = OperatingSystem.IsWindows() ? new[] { game, game.Replace('\\', '/'), dotSegmentGame }
        : new[] { game, dotSegmentGame };
    foreach (var configured in selections)
    {
        Check(folder, configured, true);
        if (!GamePaths.SameExecutableSelection(configured, configured))
            throw new Exception($"Launch preparation rejected the unchanged selection: {configured}");
        if (Path.GetFullPath(configured) != game)
            throw new Exception($"Expected the normalized launch and title verification path: {game}");
        if (GamePaths.SameExecutableSelection(configured, child))
            throw new Exception("Launch preparation accepted a different executable selection.");
    }
    if (!GamePaths.SameExecutableSelection(game, game.ToUpperInvariant()))
        throw new Exception("A case-only change should preserve the existing selection comparison.");
    foreach (var cleared in new string?[] { null, "", " " })
    {
        if (GamePaths.SameExecutableSelection(game, cleared))
            throw new Exception("Launch preparation accepted a cleared executable selection.");
    }
    Check(folder, game + ".missing.exe", false);
    Check(folder, tool, false);
    if (GamePaths.Problem(folder, tool) != GamePaths.NotThe64BitGame) throw new Exception("A 32-bit file needs its own message.");
    var truncated = Path.Combine(folder, "cut.exe");
    File.WriteAllBytes(truncated, Image(0x10B)[..0x44]);
    Check(folder, truncated, true);   // unreadable headers are left to the runner
    Console.WriteLine("Game path checks passed.");
}
finally
{
    root.Delete(recursive: true);
}
