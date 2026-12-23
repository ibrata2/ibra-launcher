// SPDX-License-Identifier: GPL-2.0-only
using System.Text.Json;
using AmericasLauncher;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

internal static class LeonidaChecks
{
    internal static void Run(string root)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "leonida")).FullName;
        var store = new LeonidaManifestStore(root);
        var service = new LeonidaService(store);
        (string Title, string FileName, string Id)[] previous =
        {
            ("Vodka", "Vodka.json", RunnerIds.Vodka),
            ("Vodka-RDNA", "Vodka_RDNA.json", RunnerIds.VodkaRdna),
            ("VIctory - Bogdy", "VIctory___Bogdy.json", RunnerIds.Bogdy),
            ("Larpcity (Community)", "Larpcity__Community_.json", RunnerIds.CnfCommunity),
            ("Larp More Better", "Larp_More_Better.json", RunnerIds.Lmb),
            ("Larp-AMD", "Larp_AMD.json", RunnerIds.CnfAmd)
        };

        var titles = previous.Select(entry => BuiltInRunners.TitleFor(entry.Id));
        var compatibility = MainWindow.LeonidaCompatibility;
        if (compatibility != "Works with: " + string.Join(", ", titles))
            throw new Exception("The Leonida card should list the six supported runners.");

        var game = Directory.CreateDirectory(Path.Combine(root, "game")).FullName;
        var backup = Path.Combine(game, "original.ini");
        File.WriteAllText(backup, "original");
        File.WriteAllText(Path.Combine(game, "vise.ini"), "replaced");
        File.WriteAllText(Path.Combine(game, "added.dll"), "added");
        foreach (var (title, file, _) in previous)
        {
            File.WriteAllText(Path.Combine(folder, file), JsonSerializer.Serialize(new
            {
                Runner = title, ExeDir = game, Tag = "old", Extra = "keep",
                Files = new[]
                {
                    new LeonidaManifest.FileEntry { Path = "vise.ini", Existed = true, Backup = backup },
                    new LeonidaManifest.FileEntry { Path = "added.dll" }
                }
            }));
        }

        // A read leaves the existing manifest untouched. An update reuses
        // the same filename and owner field so earlier versions can read it.
        var originals = Directory.GetFiles(folder).ToDictionary(path => path, File.ReadAllText);
        RunnerIdMigration.Run(root, [], []);
        foreach (var (title, file, id) in previous)
        {
            var path = Path.Combine(folder, file);
            var manifest = service.LoadManifest(id);
            if (manifest == null || manifest.RunnerId != id || manifest.Tag != "old" ||
                File.ReadAllText(path) != originals[path])
                throw new Exception("Startup or reading changed an existing Leonida record for " + id);

            manifest.Tag = "new";
            store.Save(manifest);
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            var record = json.RootElement;
            if (record.GetProperty("Runner").GetString() != title || record.TryGetProperty("RunnerId", out _) ||
                record.GetProperty("Extra").GetString() != "keep" || record.GetProperty("Tag").GetString() != "new" ||
                record.GetProperty("Files").GetArrayLength() != 2 || service.LoadManifest(id)?.Tag != "new")
                throw new Exception("An update broke the shared Leonida record for " + id);
        }
        if (Directory.GetFiles(folder).Length != previous.Length)
            throw new Exception("Startup or an update created a second Leonida record.");

        var rdna = Path.Combine(folder, "Vodka_RDNA.json");
        using (File.Open(rdna, FileMode.Open, FileAccess.Read, FileShare.Read))
            ExpectBlockedDelete(service, RunnerIds.VodkaRdna);
        if (!File.Exists(Path.Combine(game, "added.dll"))) throw new Exception("A locked record allowed file deletion.");
        service.Delete(RunnerIds.VodkaRdna);
        if (File.Exists(rdna) || service.LoadManifest(RunnerIds.Vodka) == null ||
            File.ReadAllText(Path.Combine(game, "vise.ini")) != "original" || File.Exists(Path.Combine(game, "added.dll")))
            throw new Exception("Deleting Leonida failed to restore the original files.");

        store.Save(new() { RunnerId = RunnerIds.VodkaRdna, ExeDir = game, Tag = "fresh" });
        using (var json = JsonDocument.Parse(File.ReadAllText(rdna)))
            if (json.RootElement.GetProperty("Runner").GetString() != "Vodka-RDNA" ||
                json.RootElement.TryGetProperty("RunnerId", out _))
                throw new Exception("A fresh installation must also be readable by older launchers.");

        File.WriteAllText(rdna, "{");
        RunnerIdMigration.Run(root, [], []);
        if (File.ReadAllText(rdna) != "{" || service.LoadManifest(RunnerIds.VodkaRdna) != null)
            throw new Exception("Startup should leave a damaged Leonida record alone.");
        File.Copy(Path.Combine(folder, "Vodka.json"), rdna, overwrite: true);
        var otherRunnerFile = Path.Combine(game, "added.dll");
        File.WriteAllText(otherRunnerFile, "belongs to Vodka");
        service.Delete(RunnerIds.VodkaRdna);
        if (store.Load(RunnerIds.VodkaRdna) != null || !File.Exists(rdna) || !File.Exists(otherRunnerFile))
            throw new Exception("A mismatched Leonida record must not authorize deletion.");

        // A runner without a historical name stores its ID in the same Runner field.
        store.Save(new() { RunnerId = RunnerIds.Sandbar, ExeDir = game, Tag = "future" });
        using (var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "runner-sandbar.json"))))
            if (json.RootElement.TryGetProperty("RunnerId", out _) ||
                json.RootElement.GetProperty("Runner").GetString() != RunnerIds.Sandbar ||
                service.LoadManifest(RunnerIds.Sandbar)?.RunnerId != RunnerIds.Sandbar)
                throw new Exception("A new runner should store its ID in Runner.");

        Console.WriteLine("Leonida storage compatibility and uninstall checks passed.");
    }

    private static void ExpectBlockedDelete(LeonidaService service, string id)
    {
        try { service.Delete(id); }
        catch (IOException) { return; }
        throw new Exception("Allowed changes to a locked Leonida record.");
    }
}
