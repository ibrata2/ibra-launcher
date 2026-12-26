// Copyright (c) 2026 Ibrahim Al-Khazraji / IBRA PROGRAM
// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
namespace AmericasLauncher.Services;

internal static class IbraTrainerInstall
{
    internal static readonly string[] Members = ["main.lua", "manifest.ini", "logo.png"];
    internal const string PackageHash = "612D9D70C40CA0713FD7079CDFC997732FF89650299CC43B0FE268C7E014AF0E";
    internal static void CheckPath(string path)
    {
        for (DirectoryInfo? dir = new(path); dir != null; dir = dir.Parent)
            if (dir.Exists && ((dir.Attributes & FileAttributes.ReparsePoint) != 0 || dir.LinkTarget != null))
                throw new IOException("Select the real mods folder, not a linked folder: " + dir.FullName);
    }

    // Does not touch other mods, game files, runtime settings, or saves.
    internal static string Install(string root, Stream package)
    {
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (!Directory.Exists(root) || !Path.GetFileName(root).Equals("mods", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Select an existing mods folder.");
        CheckPath(root);
        if (!File.Exists(Path.Combine(root, "ViceHook.dll")) || !File.Exists(Path.Combine(root, "ViceMenu.asi")))
            throw new IOException("ViceHook 0.31.0+ and ViceMenu are required; not bundled.");
        using var bytes = new MemoryStream();
        var buffer = new byte[8192]; int n;
        while ((n = package.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (bytes.Length + n > 1024 * 1024) throw new IOException("Package too large.");
            bytes.Write(buffer, 0, n);
        }
        if (!Convert.ToHexString(SHA256.HashData(bytes.ToArray())).Equals(PackageHash, StringComparison.OrdinalIgnoreCase))
            throw new IOException("IBRA TRAINER package checksum mismatch.");
        bytes.Position = 0;
        using var zip = new ZipArchive(bytes, ZipArchiveMode.Read);
        if (zip.Entries.Count != Members.Length) throw new IOException("Invalid package contents.");
        var scripts = Path.Combine(root, "scripts");
        var target = Path.Combine(scripts, "ibra-trainer");
        var backups = Path.Combine(root, ".ibra-trainer-backups");
        CheckPath(scripts); CheckPath(target); CheckPath(backups);
        Directory.CreateDirectory(scripts); Directory.CreateDirectory(backups);
        var id = Guid.NewGuid().ToString("N");
        var stage = Path.Combine(backups, "stage-" + id);
        var backup = Path.Combine(backups, "backup-" + id);
        Directory.CreateDirectory(stage);
        bool moved = false;
        try
        {
            foreach (var member in Members)
            {
                var name = "scripts/ibra-trainer/" + member;
                var entry = zip.Entries.SingleOrDefault(e => e.FullName == name);
                if (entry == null || entry.Length <= 0 || entry.Length > 512 * 1024)
                    throw new IOException("Invalid package entry: " + name);
                using var input = entry.Open();
                using var output = new FileStream(Path.Combine(stage, member), FileMode.CreateNew);
                input.CopyTo(output);
                if (output.Length != entry.Length) throw new IOException("Incomplete package entry.");
            }
            var store = Path.Combine(target, "store.json");
            if (File.Exists(store))
            {
                var fi = new FileInfo(store);
                if ((fi.Attributes & FileAttributes.ReparsePoint) != 0 || fi.LinkTarget != null)
                    throw new IOException("Trainer storage is a link.");
                File.Copy(store, Path.Combine(stage, "store.json"));
            }
            if (Directory.Exists(target)) { Directory.Move(target, backup); moved = true; }
            Directory.Move(stage, target);
            return target;
        }
        catch
        {
            if (moved && !Directory.Exists(target)) Directory.Move(backup, target);
            throw;
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
    }
}
