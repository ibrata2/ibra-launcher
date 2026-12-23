// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using AmericasLauncher.Services;

internal static class VodkaSwapChecks
{
    internal static void RunChild(string root, string zip, string stop)
    {
        var store = new SharedSaves(Path.Combine(Path.GetDirectoryName(root)!, "shared"));
        using var lease = store.BeginPrivateMutation();
        VodkaReleaseSwap.Install(zip, true, "vodka.zip", root, lease, WriteState, step =>
        {
            if (step != stop) return;
            File.WriteAllText(root + ".test-ready", step);
            Thread.Sleep(Timeout.Infinite);
        });
    }

    internal static void Run(string temp)
    {
        var store = new SharedSaves(Path.Combine(temp, "shared"));
        var root = Path.Combine(temp, "vodka");
        var save = FileAt(root, "data/7952987A/saves/slot", "progression");
        var settings = FileAt(root, "data/7952987A/settings.ini", "settings");
        var storage = FileAt(root, "data/7952987A/storage/state", "storage");
        var mod = FileAt(root, "mods/mod.dat", "mod");
        var unknown = FileAt(root, "scripts/my-local-tool.ps1", "unknown");
        var shader = FileAt(root, "shader-replace/123a.pixel.dxil", "old shader");
        var sidecars = new[] { "cbvs", "srvs", "tsrvs", "tuavs" }.Select(kind => "shader-replace/2dc364df5d3278b8.compute." + kind).ToArray();
        foreach (var sidecar in sidecars) FileAt(root, sidecar, "old sidecar");
        var program = FileAt(root, "vodka.exe", "old binary");
        var players = new[] { save, settings, storage, mod, unknown };
        var hashes = players.Select(Hash).ToArray();

        void Preserved() => Check(players.Select(Hash).SequenceEqual(hashes), "preserves player data hashes");
        using (var play = store.BeginVerifiedPlay("vodka", "Vodka", save))
            Reject(() => store.BeginPrivateMutation(), "updater blocked by guarded play");
        using (var mutation = store.BeginPrivateMutation())
        {
            Reject(() => new SharedSaves(Path.Combine(temp, "shared")).BeginPrivateMutation(), "second save mutation blocked");
            Reject(() => store.BeginPlay("vodka", "Vodka", _ => save, requireLease: true), "custom Vodka play blocked");
        }

        var flat = MakeZip(temp, "flat.zip", "data/slot");
        var wrapped = MakeZip(temp, "wrapped.zip", "package/data/slot", "package/vodka.exe");
        var collidingUnknown = MakeZip(temp, "unknown.zip", "vodka.exe", "scripts/my-local-tool.ps1");
        var good = MakeZip(temp, "good.zip", ["package/vodka.exe", "package/shader-replace/123a.pixel.dxil", "package/scripts/get-runtimes.ps1",
            .. sidecars.Select(path => "package/" + path)]);
        using (var lease = store.BeginPrivateMutation())
        {
            Reject(() => VodkaReleaseSwap.Install(flat, true, "flat.zip", root, lease, WriteState), "flat protected collision");
            Reject(() => VodkaReleaseSwap.Install(wrapped, true, "wrapped.zip", root, lease, WriteState), "wrapped protected collision");
            Reject(() => VodkaReleaseSwap.Install(collidingUnknown, true, "unknown.zip", root, lease, WriteState), "unknown player collision");
            Reject(() => VodkaReleaseSwap.Install(program, false, "vodka.exe", root, lease, WriteState), "populated EXE install without metadata");
            foreach (var stop in new[] { "carried", "aside" })
            {
                Reject(() => VodkaReleaseSwap.Install(good, true, "good.zip", root, lease, WriteState, step =>
                {
                    if (step == stop) throw new IOException("Injected failure");
                }), "managed failure at " + stop);
                Preserved();
                Check(File.ReadAllText(program) == "old binary" && !VodkaReleaseSwap.IsPending(root), "rollback restores old release");
            }
        }

        foreach (var stop in new[] { "carried", "aside" })
        {
            Interrupt(root, good, stop);
            Check(VodkaReleaseSwap.IsPending(root), "durable record after termination at " + stop);
            using var lease = store.BeginPrivateMutation();
            VodkaReleaseSwap.Recover(root, lease);
            Preserved();
            Check(File.ReadAllText(program) == "old binary" && !VodkaReleaseSwap.IsPending(root), "successful recovery at " + stop);
        }

        Interrupt(root, good, "aside");
        Directory.CreateDirectory(root); // Competing outside change makes the two old-root candidates ambiguous.
        var conflicting = FileAt(root, "save", "keep this too");
        using (var lease = store.BeginPrivateMutation())
        {
            Reject(() => VodkaReleaseSwap.Install(good, true, "good.zip", root, lease, WriteState), "ambiguous retry fails closed");
            Check(File.ReadAllText(conflicting) == "keep this too" && VodkaReleaseSwap.IsPending(root)
                && Directory.EnumerateDirectories(temp, "vodka.install-old.*").Any()
                && Directory.EnumerateDirectories(temp, "vodka.install-stage.*").Any(), "all recovery candidates remain");
            File.Delete(conflicting);
            Directory.Delete(root);
            VodkaReleaseSwap.Install(good, true, "good.zip", root, lease, WriteState);
            Preserved();
            Check(File.ReadAllText(shader) == "package" && File.ReadAllText(program) == "package"
                && sidecars.All(path => File.ReadAllText(Path.Combine(root, path)) == "package")
                && !VodkaReleaseSwap.IsPending(root), "valid update replaces managed assets");
        }

        Interrupt(root, good, "published");
        var rollback = Directory.GetDirectories(temp, "vodka.install-old.*").Single();
        var surprise = FileAt(rollback, "unaccounted", "keep this");
        using (var lease = store.BeginPrivateMutation())
        {
            Reject(() => VodkaReleaseSwap.Recover(root, lease), "unaccounted rollback file blocks cleanup");
            Check(File.ReadAllText(surprise) == "keep this" && VodkaReleaseSwap.IsPending(root), "unaccounted rollback file survives");
            File.Delete(surprise);
            VodkaReleaseSwap.Recover(root, lease);
            Preserved();
            Check(File.ReadAllText(program) == "package" && !VodkaReleaseSwap.IsPending(root), "published update finishes recovery");
        }

        var legacy = Path.Combine(temp, "legacy");
        var migrated = Path.Combine(temp, "migrated");
        FileAt(legacy, "data/save", "legacy save");
        FileAt(legacy, "cache/item", "legacy cache");
        var cache = FileAt(migrated, "cache/existing", "existing");
        using (var lease = store.BeginPrivateMutation())
        {
            Reject(() => VodkaFolderMigration.MovePlayerData(legacy, migrated, lease), "migration collision stops before moving data");
            Check(File.Exists(Path.Combine(legacy, "data", "save"))
                && VodkaFolderMigration.EffectiveDataRoot(Path.Combine(legacy, "data"), Path.Combine(migrated, "data")) == Path.Combine(legacy, "data"),
                "migration retains source and effective legacy root on failure");
            File.Delete(cache);
            Directory.Delete(Path.GetDirectoryName(cache)!);
            Check(VodkaFolderMigration.MovePlayerData(legacy, migrated, lease) == 2
                && VodkaFolderMigration.MovePlayerData(legacy, migrated, lease) == 0, "migration can retry and verify completion");
            Check(File.ReadAllText(Path.Combine(migrated, "data", "save")) == "legacy save", "legacy hash retained");
        }

        var manualLegacy = Path.Combine(temp, "manual-legacy");
        var manualRoot = Path.Combine(temp, "manual-vodka");
        var legacySlot = FileAt(manualLegacy, "data/save", "legacy");
        var legacyCache = FileAt(manualLegacy, "cache/item", "cache");
        var existingSlot = FileAt(manualRoot, "data/save", "existing");
        using (var play = store.BeginVerifiedPlay("vodka", "Vodka", legacySlot))
            Reject(() => store.BeginPrivateMutation(), "Lost your saves cannot run during Play");
        using (var lease = store.BeginPrivateMutation())
        {
            Reject(() => VodkaFolderMigration.MovePlayerData(manualLegacy, manualRoot, lease, savesOnly: true),
                "Lost your saves refuses an occupied destination");
            Check(File.ReadAllText(existingSlot) == "existing" && File.ReadAllText(legacySlot) == "legacy",
                "both progressions survive manual recovery refusal");
            File.Delete(existingSlot);
            Directory.Delete(Path.GetDirectoryName(existingSlot)!);
            Check(VodkaFolderMigration.MovePlayerData(manualLegacy, manualRoot, lease, savesOnly: true) == 1
                && File.ReadAllText(existingSlot) == "legacy" && File.Exists(legacyCache),
                "Lost your saves moves only legacy data");
        }

        var peer = new SharedSaves.Runner("peer", "Peer",
            Directory.CreateDirectory(Path.Combine(temp, "peer", "7952987A", "saves")).FullName);
        var vodka = new SharedSaves.Runner("vodka", "Vodka", Path.GetDirectoryName(save)!);
        var slot = Directory.CreateDirectory(Path.Combine(vodka.Folder, "user", "profile", "SARC0000", "v18")).FullName;
        var header = new byte[296];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(16), 1796068818);
        System.Text.Encoding.Unicode.GetBytes("Original chapter").CopyTo(header, 36);
        File.WriteAllBytes(Path.Combine(slot, "1"), header);
        File.WriteAllText(Path.Combine(slot, "0"), "shared fixture");
        store.Enable([vodka, peer], vodka);
        try
        {
            using var lease = store.BeginPrivateMutation();
            Reject(() => VodkaReleaseSwap.Install(good, true, "good.zip", root, lease, WriteState), "shared mapping blocks update");
            Reject(() => VodkaFolderMigration.MovePlayerData(manualLegacy, manualRoot, lease, savesOnly: true),
                "active Shared Saves blocks manual migration even for other paths");
            Check(SaveJunction.PointsTo(vodka.Folder, store.Folder), "shared mapping survives rejection");
        }
        finally { store.Disable(); }
        Preserved();
        Console.WriteLine("Vodka updater checks passed.");
    }

    private static string WriteState(string stage)
    {
        FileAt(stage, ".al-release.txt", "exe=vodka.exe");
        return ".al-release.txt";
    }

    private static void Interrupt(string root, string zip, string stop)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(VodkaSwapChecks).Assembly.Location);
        foreach (var arg in new[] { "--vodka-writer", root, zip, stop }) start.ArgumentList.Add(arg);
        var marker = root + ".test-ready";
        using var process = Process.Start(start)!;
        try
        {
            var timeout = Stopwatch.StartNew();
            while (!File.Exists(marker) && timeout.Elapsed < TimeSpan.FromSeconds(15) && !process.HasExited) Thread.Sleep(25);
            Check(File.Exists(marker), "child reached " + stop);
        }
        finally
        {
            if (!process.HasExited) process.Kill();
            Check(process.WaitForExit(5000), "test writer terminated");
            File.Delete(marker);
        }
    }

    private static string MakeZip(string temp, string name, params string[] entries)
    {
        var path = Path.Combine(temp, name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var entry in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(entry).Open());
            writer.Write("package");
        }
        return path;
    }

    private static string FileAt(string root, string path, string text)
    {
        var target = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, text);
        return target;
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception("FAILED: " + what);
    }

    private static void Reject(Action action, string what)
    {
        try { action(); }
        catch (IOException) { return; }
        throw new Exception("ALLOWED: " + what);
    }
}
