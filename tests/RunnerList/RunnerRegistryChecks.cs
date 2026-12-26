// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

internal static class RunnerRegistryChecks
{
    public static void Run(IEnumerable<RunnerProfile> shipped)
    {
        // Discover new constants even if the author forgot both the title and the definition.
        var ids = typeof(RunnerIds).GetFields()
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();
        var catalog = typeof(BuiltInRunners).GetFields()
            .Where(field => field.FieldType == typeof(BuiltInRunner))
            .Select(field => (BuiltInRunner)field.GetValue(null)!);
        CheckIds("built-in catalog", ids, catalog.Select(runner => runner.Id));

        var registry = new RunnerRegistry(shipped);
        foreach (var id in ids)
        {
            if (id != id.ToLowerInvariant() || string.IsNullOrWhiteSpace(BuiltInRunners.Find(id)?.Title))
                throw new Exception($"Missing title or noncanonical runner ID '{id}'.");

            // Custom slots receive their installation methods from GetProfileDefinition.
            // Every other built-in must have its own entry, even if it uses ordinary Git.
            if (!RunnerIds.IsCustomSlot(id) && RunnerRegistry.FindBuiltInDefinition(id)?.Id != id)
                throw new Exception($"Missing built-in definition for '{id}'.");
        }

        // Include all optional custom slots. Project-Kovak is still recognized in
        // old configurations but deliberately has no entry on either page.
        var listed = registry.LaunchGameCards.Select(card => card.RunnerId)
            .Concat(registry.OtherRunnerCards(RunnerIds.CustomSlots).Select(card => card.RunnerId));
        CheckIds("runner pages", ids.Where(id => id != RunnerIds.Kovak), listed);

        // The sidebar and the individual cards use the same runner IDs on both pages.
        var launchBadges = registry.LaunchGameCards.Where(card => card.IsNew).Select(card => card.NewTagKey);
        var otherBadges = registry.OtherRunnerCards([]).Where(card => card.IsNew).Select(card => card.NewTagKey);
        CheckIds("Launch Game badges", ["runner:ibra-darner", "runner:ibra-vodka", "runner:vodka", "runner:vodka-rdna"], launchBadges);
        CheckIds("Other Runners badges", ["runner:minixs", "runner:cnf-gimzzy"], otherBadges);

        foreach (var runner in Enum.GetValues<CnfRunner>())
        {
            var id = RunnerRegistry.CnfId(runner);
            if (registry.FindCard(id)?.Cnf != runner)
                throw new Exception($"CNF shortcut '{id}' does not open {runner}.");
        }

        // The CNF rows share one handler. Each dedicated release needs its own
        // install, play and update actions bound by MainWindow.
        var releases = ids.Where(id => RunnerRegistry.FindBuiltInDefinition(id)?.Offers(InstallationKind.DedicatedRelease) == true);
        CheckIds("dedicated release rows", releases, registry.DedicatedProfiles.Select(profile => profile.Id));
        CheckIds("dedicated release handlers", releases, MainWindow.DedicatedReleaseIds);

        // These are the only folder imports outside of the shared CNF panel.
        // Each needs a dedicated factory for the path, adoption and move actions.
        var folders = registry.ImportTargets.Where(entry => entry.Cnf == null &&
            entry.ExistingInstallation.Kind == ExistingInstallationKind.Folder);
        foreach (var target in folders)
            if (!MainWindow.DedicatedReleaseIds.Contains(target.Id))
                throw new Exception($"Missing dedicated folder handler for {target.Id}.");
        foreach (var target in registry.ImportTargets)
        {
            var layout = target.ExistingInstallation;
            if (string.IsNullOrEmpty(layout.RelativeExe) ||
                layout.AllowEmptyFolder && layout.Kind != ExistingInstallationKind.Folder)
                throw new Exception($"Invalid existing installation layout for {target.Id}.");
        }
        var preferred = registry.ImportTargets.Where(entry => entry.ExistingInstallation.PreferredForUnknownBuild)
            .GroupBy(entry => entry.ExistingInstallation.RelativeExe, StringComparer.OrdinalIgnoreCase);
        if (preferred.Any(group => group.Count() > 1))
            throw new Exception("More than one runner is the default for an unidentified executable.");
        CheckSharedEngines(registry);
        if (LaunchService.CmdArguments("").Contains("AL_ARGS") || !LaunchService.CmdArguments("run").Contains("%AL_ARGS%"))
            throw new Exception("A runner without arguments receives the literal %AL_ARGS%.");
        CheckShortcutArguments(registry);
        Console.WriteLine("Runner catalog, page and dedicated action checks passed.");
    }

    // IBRA Darner and IBRA Vodka start the engine that is installed for the original card.
    private static void CheckSharedEngines(RunnerRegistry registry)
    {
        var installed = new Dictionary<string, string>
        {
            [RunnerIds.Darner] = Path.GetFullPath(Path.Combine("game", "darner.exe")),
            [RunnerIds.Vodka] = Path.GetFullPath(Path.Combine("vodka", "vodka.exe"))
        };
        var before = RunnerService.EngineExe;
        try
        {
            foreach (var (id, engine) in new[] { (RunnerIds.IbraDarner, RunnerIds.Darner), (RunnerIds.IbraVodka, RunnerIds.Vodka) })
            {
                var profile = registry.FindProfile(id) ?? throw new Exception($"Missing profile for {id}.");
                // An empty launchArgs opened the runner without a game (v1.0.5).
                if (profile.LaunchArgs != "run \"{gameExe}\" --execute") throw new Exception($"{id} does not start the game.");
                if (profile.Definition.EngineId != engine) throw new Exception($"{id} starts the wrong engine.");
                RunnerService.EngineExe = key => installed.GetValueOrDefault(key);
                if (RunnerService.ExePath(profile) != installed[engine]
                    || RunnerService.RunDir(profile) != Path.GetDirectoryName(installed[engine]))
                    throw new Exception($"{id} does not start the installed {engine}.");
                RunnerService.EngineExe = _ => null;
                if (File.Exists(RunnerService.ExePath(profile))) throw new Exception($"{id} looks installed without its engine.");
            }
            var vodka = registry.FindProfile(RunnerIds.Vodka)!;
            var ibra = registry.FindProfile(RunnerIds.IbraVodka)!;
            if (RunnerService.VodkaDataRootFor(ibra) == RunnerService.VodkaDataRootFor(vodka))
                throw new Exception("IBRA Vodka must not write to Vodka's saves.");
            if (RunnerService.VodkaModsFor(ibra) != RunnerService.VodkaModsFor(vodka))
                throw new Exception("IBRA Vodka must load Vodka's mods.");
            if (SaveSourceIds.ForRunner(RunnerIds.IbraDarner) != RunnerIds.Darner)
                throw new Exception("IBRA Darner must continue Darner's saves.");
        }
        finally { RunnerService.EngineExe = before; }
    }

    private static void CheckShortcutArguments(RunnerRegistry registry)
    {
        // Steam remembers both switches. If both are on, closing at launch takes
        // precedence only when the chosen runner can report that the game started.
        void Check(string id, string desktop, string? steam = null)
        {
            var card = registry.FindCard(id) ?? throw new Exception($"Missing card for {id}.");
            string Arguments(LauncherOptions options) =>
                MainWindow.PlayShortcutArguments(card, options, "s", closeOnStart: true, exitOnClose: true, tray: true);

            if (Arguments(card.Definition.LauncherOptions) != desktop)
                throw new Exception($"Unexpected Desktop shortcut for {id}.");
            if (Arguments(MainWindow.SteamLauncherOptions(card)) != (steam ?? desktop))
                throw new Exception($"Unexpected Steam shortcut for {id}.");
        }

        Check(RunnerIds.VodkaRdna, "--play vodka-rdna --console s --close-on-start --tray");
        Check(RunnerIds.IbraDarner, "--play ibra-darner --close-on-start --tray");
        Check(RunnerIds.IbraVodka, "--play ibra-vodka --console s --close-on-start --tray");
        Check(RunnerIds.Bogdy, "--play victory-bogdy --close-on-start --tray");
        Check(RunnerIds.CnfGimzzy, "--play cnf-gimzzy --exit-on-close --tray");
        Check(RunnerIds.CnfAmd, "--play cnf-amd --console s --exit-on-close --tray");
        Check(RunnerIds.Lmb, "--play lmb --console s --close-on-start --tray");
        foreach (var id in new[] { RunnerIds.Darner, RunnerIds.FoxHound, RunnerIds.ReVictory, RunnerIds.MiniXs })
            Check(id, desktop: $"--play {id} --tray", steam: $"--play {id} --exit-on-close --tray");
    }

    public static void CheckReservedIds(string root, string embedded)
    {
        var path = Path.Combine(root, "reserved.json");
        string[] reserved = ["QuickPlay", "quickplay", "__ADD_CUSTOM",
            "CNF:original", "cnf:future", "LMB", "cnf-community", "cnf-AMD"];
        var extra = reserved.Concat(["Community", "cnf-own", "Victory-Own"]).Select((id, index) => new { id, name = $"Profile {index}" });
        var edited = System.Text.Json.JsonSerializer.Serialize(extra);
        File.WriteAllText(path, edited);

        RunnerRegistry Start()
        {
            var profiles = ConfigService.LoadRunnerList(path, embedded);
            RunnerIdMigration.Run(root, profiles, []);
            return new RunnerRegistry(profiles);
        }

        // Two reserved entries differing only in case must not cause the loader
        // to overwrite the file or discard an unrelated, valid Community profile.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var registry = Start();
            if (!registry.SkippedProfiles.Select(profile => profile.Id).SequenceEqual(reserved)
                || registry.SkippedProfiles.Any(profile => string.IsNullOrWhiteSpace(profile.Reason))
                || registry.SkippedProfiles[0].Name != "Profile 0")
                throw new Exception("Missing profile or explanation in the reserved ID warning.");
            if (!registry.ConfiguredProfiles.Select(profile => profile.Id).SequenceEqual(["Community", "cnf-own", "Victory-Own"])
                || registry.FindCard("quickplay") != null
                || registry.FindCard("cnf-community")?.Cnf != CnfRunner.Community
                || registry.FindCard("lmb")?.IsLmb != true || registry.FindCard("cnf-original")?.Cnf != CnfRunner.Original)
                throw new Exception("A rejected profile shadowed a launcher command or a built-in card.");
            if (registry.OtherRunnerCards([]).Any(card => reserved.Contains(card.RunnerId, StringComparer.OrdinalIgnoreCase))
                || File.ReadAllText(path) != edited || File.Exists(path + ".bak"))
                throw new Exception("A reserved profile was listed or the edited file was replaced.");
        }

        File.WriteAllText(path, """[{"id":"MyQuickPlay","name":"Fixed"}]""");
        var corrected = Start();
        if (corrected.SkippedProfiles.Count != 0 || corrected.FindCard("MyQuickPlay")?.Title != "Fixed")
            throw new Exception("A corrected profile was still blocked after restart.");
    }

    private static void CheckIds(string source, IEnumerable<string> expected, IEnumerable<string> actual)
    {
        var required = expected.Order(StringComparer.Ordinal).ToArray();
        var found = actual.Order(StringComparer.Ordinal).ToArray();
        if (!required.SequenceEqual(found) || found.Distinct().Count() != found.Length)
            throw new Exception($"Invalid {source}. Expected [{string.Join(", ", required)}], got [{string.Join(", ", found)}].");
    }
}
