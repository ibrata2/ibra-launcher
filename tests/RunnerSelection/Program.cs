// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Models;
using AmericasLauncher.Services;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Reject(Action action)
{
    try { action(); }
    catch (ArgumentException) { return; }
    throw new InvalidOperationException("Accepted an invalid card.");
}

static RunnerProfile Profile(string id) => new() { Id = id };

static void CheckCards()
{
    foreach (var id in new[] { "darner", "revictory", "foxhound", "minixs", "custom1", "sandbar" })
    {
        var card = RunnerCard.ForProfile(Profile(id));
        Check(card.Page == RunnerPage.OtherRunners && card.RunnerId == id, id);
    }
    foreach (var id in new[] { "vodka", "vodka-rdna", "victory-bogdy", "kovak" })
    {
        var profile = Profile(id);
        var card = RunnerCard.ForProfile(profile);
        Check(card.Page == RunnerPage.LaunchGame, $"Wrong page for {id}.");
        Check(card.Profile == profile && card.RunnerId == id, $"Wrong profile for {id}.");
    }
    foreach (var runner in Enum.GetValues<CnfRunner>())
    {
        var card = RunnerCard.ForCnf(runner);
        Check(RunnerRegistry.CnfFromId(card.RunnerId) == runner, "CNF key did not round-trip.");
        Check(card.Cnf == runner && card.Profile == null && !card.IsLmb, runner.ToString());
        Check(card.EmbeddedLogKey == card.RunnerId, "A CNF runner has a separate console ID.");
    }
    Check(RunnerRegistry.CnfFromId("vodka") == null, "A profile was parsed as a CNF runner.");
    var lmb = new RunnerRegistry([]).LmbCard;
    Check(lmb.Title == "Larp More Better", "The short card label replaced the full LMB title.");
    Check(lmb.IsLmb && lmb.RunnerId == "lmb", "Unexpected LMB key.");
}

static void CheckStoredIds()
{
    foreach (var id in new[]
    {
        "vodka", "vodka-rdna", "victory-bogdy", "kovak", "darner", "revictory", "foxhound", "minixs",
        "sandbar", "custom", "custom2", "custom3", "lmb", "cnf-community", "cnf-amd", "cnf-original", "cnf-gimzzy"
    })
    {
        var runner = BuiltInRunners.Find(id.ToUpperInvariant());
        Check(runner?.Id == id && !string.IsNullOrWhiteSpace(runner.Title), $"Missing catalog entry for {id}.");
        Check(RunnerIdMigration.FromStorage(id.ToUpperInvariant()) == id, $"Failed to normalize {id}.");
        Check(RunnerIdMigration.FromShortcut(id) == id, $"Shortcut changed {id}.");
    }

    foreach (var customId in new[] { "My-Runner", "AMD", "Community", "custom42", "cnf:future" })
        Check(RunnerIdMigration.FromStorage(customId) == customId, $"Changed user ID {customId}.");
}

static void CheckCustomSlots()
{
    Check(RunnerIds.CustomSlots.SequenceEqual(["custom", "custom2", "custom3"]), "The settings slots changed.");
    foreach (var id in RunnerIds.CustomSlots)
        Check(Profile(id.ToUpperInvariant()).IsCustom, "Slot lookup depends on case.");

    var profiles = new[] { Profile("custom42"), Profile("CustomTest"), Profile("custom1") };
    var registry = new RunnerRegistry(profiles);
    var visible = registry.OtherRunnerCards([]).ToList();
    foreach (var profile in profiles)
    {
        Check(!profile.IsCustom && visible.Any(card => card.Profile == profile), "A hand-added profile disappeared: " + profile.Id);
        Check(!profile.Definition.Offers(InstallationKind.GitHubRelease), "A hand-added profile inherited slot actions.");
    }
}

static void CheckRunnerNames()
{
    var user = Profile("My-Runner");
    var vodka = Profile("VoDkA");
    var registry = new RunnerRegistry([user, vodka]);
    Check(vodka.DisplayName == "Vodka" && vodka.Definition.Id == "vodka", "Built-in ID lookup depends on case.");
    Check(registry.FindCard("VODKA")?.Profile == vodka, "The registry lost a mixed-case built-in profile.");
    Check(user.Id == "My-Runner" && user.DisplayName == "My-Runner" && user.Definition.Id == "my-runner",
        "An unknown profile needs its original ID as a fallback name.");
    Check(registry.FindCard("MY-RUNNER")?.RunnerId == "My-Runner", "A custom ID changed spelling.");
    Check(registry.DisplayName("LMB") == "Larp More Better", "A runner without a profile lost its catalog title.");
    Check(registry.DisplayName("Removed-Runner") == "Removed-Runner", "Unknown IDs must retain their spelling.");
    Check(BuiltInRunners.Find(user.Id) == null, "A custom runner leaked into the built-in catalog.");
    Check(Profile("custom").DisplayName == "Custom Runner 1" && Profile("custom3").DisplayName == "Custom Runner 3",
        "Missing custom slot names.");
    Check(registry.FindProfile("revictory")?.DisplayName == "ReVIctory", "A dedicated runner needs a name without JSON.");
    foreach (var cnf in Enum.GetValues<CnfRunner>())
    {
        var runner = BuiltInRunners.Find(RunnerRegistry.CnfId(cnf));
        Check(runner?.Title == RunnerRegistry.CnfDisplayName(cnf), "CNF title mismatch for " + cnf);
        Check(registry.CnfCard(cnf).Title == runner!.Title, "The CNF link and its panel disagree.");
    }

    Reject(() => new RunnerDefinition(" ", RunnerPage.OtherRunners, [InstallationKind.GitSource],
        new(CanCloseOnStart: true, CanCloseOnExit: true)));
}

static void CheckRegistry()
{
    var darner = Profile("darner");
    var custom = Profile("custom2");
    var userProfile = Profile("hand-edited");
    var registry = new RunnerRegistry([darner, custom, userProfile]);
    Check(registry.FindProfile("DARNER") == darner && registry.FindProfile("unknown") == null, "Incorrect ID lookup.");
    Check(registry.DedicatedProfiles.Select(profile => profile.Id)
        .SequenceEqual(["darner", "foxhound", "revictory", "minixs"]),
        "Dedicated cards are missing or out of order.");
    foreach (var profile in registry.DedicatedProfiles)
        Check(profile.Definition.Offers(InstallationKind.DedicatedRelease) && registry.FindProfile(profile.Definition.Id) == profile, "Two instances of " + profile.Id);

    foreach (var runner in new[] { CnfRunner.Original, CnfRunner.Gimzzy })
    {
        var card = registry.OtherRunnerCards([]).Single(candidate => candidate.Cnf == runner);
        Check(card.Page == RunnerPage.OtherRunners && card.Cnf == runner && card.Profile == null,
            "A CNF row must open its own panel in Other Runners.");
        Check(card == registry.CnfCard(runner) && registry.QuickPlayCards.Contains(card),
            "Quick Play and the list opened different CNF panels.");
        Check(card.EmbeddedLogKey == RunnerRegistry.CnfId(runner) && registry.FindCard(card.RunnerId) == card,
            "The CNF row and its shortcut must use the same runner and log.");
    }
    Check(!registry.OtherRunnerCards([]).Contains(registry.CnfCard(CnfRunner.Amd)), "AMD already has a card on Launch Game.");

    var edited = new RunnerRegistry([Profile("cnf-original"), Profile("CNF-GIMZZY"), darner, custom, userProfile]);
    var choices = edited.QuickPlayCards.ToArray();
    Check(choices.Select(card => card.RunnerId).SequenceEqual(
        ["cnf-original", "cnf-community", "cnf-amd", "cnf-gimzzy", "lmb", "darner", "hand-edited", "minixs"]),
        "New Setup duplicated a CNF row, changed order or exposed a custom slot.");
    Check(choices.Take(4).All(card => card.Cnf != null && card.Profile == null),
        "An edited CNF row opened a generic profile setup.");
    var steam = edited.SteamCards([]).ToDictionary(card => card.RunnerId);
    Check(steam.Count == choices.Length + 2 && steam.ContainsKey("foxhound") && steam.ContainsKey("revictory")
        && choices.All(card => steam.ContainsKey(card.RunnerId)), "Steam and Home disagree on available runners.");
    Check(!steam.ContainsKey(custom.Id) && edited.SteamCards(["CUSTOM2"]).Count(card => card.Profile == custom) == 1,
        "Steam should only offer custom slots added to Other Runners.");
    Check(steam["lmb"].AcceptsConsoleArgument, "LMB shortcuts must keep the console selection.");
    Check(!steam["cnf-gimzzy"].AcceptsConsoleArgument && steam["cnf-amd"].AcceptsConsoleArgument,
        "Steam passed a console argument to the wrong CNF script.");

    var customCard = registry.FindCard(custom.Id)!;
    var changed = new List<string?>();
    customCard.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
    custom.HealthState = RunnerHealthState.UpdateAvailable;
    custom.SetCustomName("Edited name");
    Check(changed.SequenceEqual([nameof(RunnerCard.HealthState), nameof(RunnerCard.Title)]),
        "Profile status or title changes were not forwarded to the list.");
    Check(registry.DisplayName("CUSTOM2") == "Edited name", "The catalog title hid a renamed custom slot.");
    Check(customCard.Title == custom.DisplayName, "The card cached the default title after renaming a slot.");
    Check(registry.FindProfile("CUSTOM2")?.DisplayName == custom.DisplayName, "The registry copied a mutable custom profile.");
    custom.SetCustomName(null);
    Check(customCard.Title == "Custom Runner 2", "Removing a slot left its previous name on the card.");
    Check(custom.Definition.InstallationMethods.SequenceEqual([InstallationKind.GitSource, InstallationKind.GitHubRelease]),
        "A custom runner needs both source and release actions.");
    Check(userProfile.Definition.InstallationMethods.SequenceEqual([InstallationKind.GitSource]),
        "An unknown runners.json profile lost its Git workflow.");
    Check(!RunnerRegistry.IsProfileId("CNF:original") && !RunnerRegistry.IsProfileId("LMB"),
        "Reserved cards can be shadowed by a profile.");
    var registryWithReservedIds = new RunnerRegistry([Profile("lmb"), Profile("cnf:amd"), Profile("cnf-amd"), Profile("amd")]);
    Check(registryWithReservedIds.ConfiguredProfiles.Count == 1 &&
        registryWithReservedIds.FindCard("amd")?.Profile?.Id == "amd" &&
        registryWithReservedIds.FindCard("cnf-amd")?.Cnf == CnfRunner.Amd, "Home tags and saved profile IDs collided.");
    Check(RunnerRegistry.FindBuiltInDefinition("cnf-amd") == RunnerCard.ForCnf(CnfRunner.Amd).Definition,
        "Registry and CNF card disagree.");
    Check(registry.LmbCard.Definition.DefaultInstallationMethod == InstallationKind.LmbPackage, "LMB lost its own installer.");
    var secondRegistry = new RunnerRegistry([]);
    Check(secondRegistry.FindProfile(RunnerIds.MiniXs) != registry.FindProfile(RunnerIds.MiniXs), "Mutable page profiles leaked between windows.");

    Check(registry.FindCard("lmb") == registry.LmbCard && registry.FindCard("custom2")?.Profile == custom,
        "Quick Play lost a runner without a built-in profile.");
    Check(registry.FindCard("cnf-amd")?.Cnf == CnfRunner.Amd &&
        registry.FindCard("minixs")?.Profile == registry.FindProfile(RunnerIds.MiniXs),
        "Welcome setup and Home use different runner mappings.");
    Check(registry.FindCard("removed") == null, "Unknown Quick Play ID silently chose a different card.");
    foreach (var (runner, id, legacy) in new[]
    {
        (CnfRunner.Original, "cnf-original", "original-cnf"),
        (CnfRunner.Community, "cnf-community", "larpcity"),
        (CnfRunner.Amd, "cnf-amd", "larp-amd"),
        (CnfRunner.Gimzzy, "cnf-gimzzy", "gimzzy")
    })
    {
        var panel = registry.FindCard(id);
        Check(panel?.Cnf == runner && panel.RunnerId == id && panel.EmbeddedLogKey == id, "Wrong panel or log for " + id);
        Check(RunnerRegistry.CnfId(runner) == id, "Changed stored ID for " + runner);
        foreach (var alias in new[] { id, id.Replace('-', ':'), legacy, legacy.ToUpperInvariant() })
            Check(RunnerIdMigration.FromShortcut(alias) == id, "Lost shortcut " + alias);
    }
    Check(RunnerIdMigration.FromShortcut("community") == "cnf-community", "Lost Community shortcut.");
    Check(RunnerIdMigration.FromShortcut("cnf:lmb") == "lmb", "Lost legacy LMB ID.");
    Check(RunnerIdMigration.FromShortcut("amd") == "amd" && RunnerIdMigration.FromStorage("community") == "community",
        "A short name was interpreted as a CNF ID outside its original context.");

    var legacyProfile = Profile("nvidia");
    _ = legacyProfile.Definition;
    legacyProfile.Id = "darner";
    Check(legacyProfile.Definition.Offers(InstallationKind.DedicatedRelease) && legacyProfile.Definition.Id == RunnerIds.Darner && legacyProfile.DisplayName == "Darner", "ID migration retained a stale definition.");
    var options = new LauncherOptions(CanCloseOnStart: true, CanCloseOnExit: true);
    Reject(() => new RunnerDefinition(RunnerIds.Vodka, RunnerPage.LaunchGame, [], options));
    Reject(() => new RunnerDefinition(RunnerIds.Vodka, RunnerPage.LaunchGame,
        [InstallationKind.GitSource, InstallationKind.GitSource], options));
}

static void CheckSetupOrder()
{
    // An edited runners.json can put MiniXS before Vodka and still contain
    // old CNF and Kovak rows. Neither picker should add a second MiniXS or CNF.
    var registry = new RunnerRegistry(new[]
    {
        "minixs", "custom2", "cnf-original", "hand-edited", "kovak", "vodka", "darner"
    }.Select(Profile));

    string[] panels = ["cnf-original", "cnf-community", "cnf-amd", "cnf-gimzzy", "lmb"];
    Check(registry.QuickPlayCards.Select(card => card.RunnerId).SequenceEqual(
        [.. panels, "minixs", "hand-edited", "vodka", "darner"]),
        "Quick Play changed the order of the configured profiles.");
    Check(registry.SteamCards(["custom2"]).Select(card => card.RunnerId).SequenceEqual(
        [.. panels, "minixs", "custom2", "hand-edited", "vodka", "darner", "foxhound", "revictory"]),
        "Steam should append only the dedicated downloads missing from runners.json.");
}

static void CheckRunnerLists()
{
    var registry = new RunnerRegistry(new[]
    {
        "custom", "custom2", "custom3", "darner", "sandbar", "victory-bogdy", "vodka", "vodka-rdna", "kovak", "hand-edited"
    }.Select(Profile));

    // These are the choices offered by the original Desktop shortcut dialogs.
    // They must survive moving a card or changing the way a runner is installed.
    void CheckOptions(string id, bool canCloseOnStart, bool canCloseOnExit)
    {
        var card = registry.FindCard(id) ?? throw new Exception($"Missing card for {id}.");
        var expected = new LauncherOptions(canCloseOnStart, canCloseOnExit);
        Check(card.Definition.LauncherOptions == expected, $"Unexpected launcher options for {id}.");
    }

    foreach (var id in new[] { "vodka", "vodka-rdna", "victory-bogdy", "lmb", "sandbar", "kovak", "hand-edited", "custom", "custom2", "custom3" })
        CheckOptions(id, canCloseOnStart: true, canCloseOnExit: true);
    foreach (var id in new[] { "cnf-original", "cnf-community", "cnf-amd", "cnf-gimzzy" })
        CheckOptions(id, canCloseOnStart: false, canCloseOnExit: true);
    foreach (var id in new[] { "darner", "foxhound", "revictory", "minixs" })
        CheckOptions(id, canCloseOnStart: false, canCloseOnExit: false);

    var launch = registry.LaunchGameCards;
    // A stale or duplicated ID in the added slots must not enqueue another check.
    var other = registry.OtherRunnerCards(["custom3", "custom", "CUSTOM3", "vodka", "missing"]).ToList();
    Check(launch.Select(card => card.RunnerId).SequenceEqual(
        ["vodka", "vodka-rdna", "cnf-community", "cnf-amd", "victory-bogdy", "lmb"]),
        "Launch Game includes a hidden runner or lost its default order.");
    Check(other.Select(card => card.RunnerId).SequenceEqual(
        ["sandbar", "hand-edited", "darner", "foxhound", "revictory", "minixs", "cnf-original", "cnf-gimzzy", "custom3", "custom"]),
        "Other Runners lost a profile, included an unused slot or changed the order of the added slots.");

    // A shortcut must open the panel in the same list that checks this variant for updates.
    foreach (var runner in Enum.GetValues<CnfRunner>())
    {
        var row = launch.Concat(other).Single(card => card.Cnf == runner);
        var panel = registry.FindCard(row.RunnerId);
        var expectedPage = runner is CnfRunner.Original or CnfRunner.Gimzzy ? RunnerPage.OtherRunners : RunnerPage.LaunchGame;
        Check(row == panel && row.Page == expectedPage, "Incorrect CNF panel for " + runner);
        Check(row.EmbeddedLogKey == RunnerRegistry.CnfId(runner), "Incorrect CNF log for " + runner);
        Check(RunnerRegistry.CnfFromId(row.RunnerId.ToUpperInvariant()) == runner,
            "The shortcut depends on case or list placement for " + runner);
    }

    var allIds = launch.Concat(other).Select(card => card.RunnerId).ToArray();
    Check(allIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() == allIds.Length, "Two rows share a runner ID.");
    Check(registry.FindCard("kovak") is { Page: RunnerPage.LaunchGame, Profile: not null }, "A legacy shortcut lost its detail panel.");
    Check(registry.OtherRunnerCards([]).All(card => !card.IsCustom), "Removed slots stayed in the list.");
    var minimal = new RunnerRegistry([]);
    Check(minimal.LaunchGameCards.Select(card => card.RunnerId).SequenceEqual(["cnf-community", "cnf-amd", "lmb"]),
        "A missing profile caused an extra check or hid a standalone card.");
    Check(minimal.DefaultLaunchGameCard == minimal.LaunchGameCards.First(),
        "Launch Game chose a missing profile instead of its first available card.");
}

static void CheckSharedCardState()
{
    var registry = new RunnerRegistry([new RunnerProfile { Id = "vodka", IsNew = true }]);
    var visible = registry.LaunchGameCards.Concat(registry.OtherRunnerCards([])).ToArray();
    foreach (var card in visible)
    {
        Check(registry.FindCard(card.RunnerId) == card, "The list copied " + card.RunnerId);
        Check(registry.SteamCards([]).Contains(card), "Steam got a different card for " + card.RunnerId);
    }

    var gimzzy = registry.CnfCard(CnfRunner.Gimzzy);
    var vodka = registry.FindCard("vodka")!;
    var changes = new List<string?>();
    gimzzy.PropertyChanged += (_, change) => changes.Add(change.PropertyName);
    Check(gimzzy.IsNew && vodka.IsNew, "Missing New badge on a standalone panel or profile.");
    gimzzy.IsFavorite = true;
    gimzzy.SetPanelStatus(installed: true, hasUpdate: true);
    gimzzy.MarkSeen();
    gimzzy.MarkSeen();
    Check(changes.SequenceEqual([nameof(RunnerCard.IsFavorite), nameof(RunnerCard.HealthState), nameof(RunnerCard.IsNew)]),
        "Duplicated or missing card notifications.");
    var restored = registry.OtherRunnerCards([]).Single(card => card.Cnf == CnfRunner.Gimzzy);
    Check(restored == gimzzy && restored.IsFavorite && !restored.IsNew && restored.HealthState == RunnerHealthState.UpdateAvailable,
        "Rebuilding Other Runners reset the card.");
    Check(vodka.IsNew && !vodka.IsFavorite, "Another runner inherited Gimzzy's badges.");
    registry.LmbCard.SetPanelStatus(installed: false, hasUpdate: true);
    Check(registry.LmbCard.HealthState == RunnerHealthState.NotInstalled, "An absent installation showed an update.");
    var nextWindow = new RunnerRegistry([]).CnfCard(CnfRunner.Gimzzy);
    Check(nextWindow.IsNew && !nextWindow.IsFavorite && nextWindow.HealthState == RunnerHealthState.NotInstalled,
        "A new window inherited card state before loading its own settings.");
}

static void CheckInstallMethods()
{
    var vodka = Profile("vodka");
    var vodkaRdna = Profile("vodka-rdna");
    var bogdy = Profile("victory-bogdy");
    Check(vodka.Definition.DefaultInstallationMethod == InstallationKind.GitHubRelease && !vodka.UsesSourceChannels,
        "Vodka still uses a source channel.");
    Check(vodkaRdna.UsesSourceChannels && vodkaRdna.Definition.DefaultInstallationMethod.RequiresBuild(), "RDNA lost its build step.");
    Check(bogdy.Definition.DefaultInstallationMethod == InstallationKind.BogdyPackage, "Bogdy bypassed its package installer.");
    Check(vodka.Supports(RunnerCapability.ProPreset) && !vodkaRdna.Supports(RunnerCapability.ProPreset),
        "The three-way console switch must be specific to Vodka.");
    Check(!vodka.Supports(RunnerCapability.ShaderReplacement) && vodkaRdna.Supports(RunnerCapability.ShaderReplacement),
        "Wrong shader replacement action.");
    Check(bogdy.Supports(RunnerCapability.ConsolePicker) && !bogdy.Supports(RunnerCapability.ConsoleArgument),
        "Bogdy's picture mode must not enable --console in shortcuts.");
    Check(vodkaRdna.Supports(RunnerCapability.ConsoleArgument) && vodkaRdna.Supports(RunnerCapability.FirstInstallPresets),
        "RDNA lost its shortcut console or its first-install presets.");
    var kovak = Profile("kovak");
    Check(kovak.Supports(RunnerCapability.VodkaBuildTools) && !kovak.Supports(RunnerCapability.FirstInstallPresets),
        "Sharing build tools must not open another runner's first-install dialog.");
    Check(kovak.Definition.EnvironmentPrefix == "KOVAK_" && vodkaRdna.Definition.EnvironmentPrefix == "LARP_",
        "Incorrect launch option prefix.");
    foreach (var method in Enum.GetValues<InstallationKind>())
        Check(method.RequiresBuild() == (method is InstallationKind.GitSource or InstallationKind.ChannelSource),
            "Wrong Build availability for " + method);
}

static void CheckConsoleSelection()
{
    var state = new RunnerSelectionState();
    var foxHound = Profile("foxhound");
    var darner = Profile("darner");
    var registry = new RunnerRegistry([foxHound, darner]);
    var foxCard = registry.FindCard(foxHound.Id)!;
    var darnerCard = registry.FindCard(darner.Id)!;
    state.RestoreOtherRunner([foxCard, darnerCard], foxHound.Id);
    state.ShowOtherRunners();
    Check(state.Current?.Profile == foxHound && state.Current.RunnerId == foxHound.Id && state.Current.EmbeddedLogKey == null,
        "An external console must leave the selected profile intact.");
    state.SelectOtherRunner(darnerCard);
    Check(state.Current?.EmbeddedLogKey == darner.Id, "The next profile did not recover its embedded console.");
    state.ShowLaunchGameCard(registry.LmbCard);
    Check(state.Current?.EmbeddedLogKey == "lmb", "LMB has a console without a profile.");
    state.ShowLaunchGameCard(registry.CnfCard(CnfRunner.Amd));
    Check(state.Current?.EmbeddedLogKey == "cnf-amd", "CNF lost its version-specific console.");
}

static void CheckNavigation()
{
    var darner = RunnerCard.ForProfile(Profile("darner"));
    var custom = RunnerCard.ForProfile(Profile("custom1"));
    var state = new RunnerSelectionState();
    var seen = new List<string?>();
    state.CurrentChanged += () => seen.Add(state.Current?.RunnerId);

    state.RestoreOtherRunner([custom, darner], "DARNER");
    Check(state.Current == null && state.OtherRunnersCard == darner, "Startup activated a hidden card.");
    state.ShowOtherRunners();
    state.ShowOtherRunners();   // Re-entering the same page must not notify observers twice.
    state.RestoreOtherRunner([darner, custom], "darner");
    state.SelectOtherRunner(custom);

    state.ShowLaunchGameCard(RunnerCard.ForProfile(Profile("vodka-rdna")));
    var buildOwner = state.Current;
    state.ShowLaunchGameCard(RunnerCard.ForProfile(Profile("vodka")));
    state.ShowLaunchGameCard(RunnerCard.ForProfile(Profile("victory-bogdy")));
    Check(buildOwner?.RunnerId == "vodka-rdna", "Changing cards changed the captured operation owner.");
    Check(state.OtherRunnersCard == custom, "Launch Game replaced the Other Runners selection.");

    state.RestoreOtherRunner([darner], "custom1");
    Check(state.Current?.RunnerId == "victory-bogdy", "Rebuilding Other Runners replaced the visible card.");
    state.ShowOtherRunners();
    Check(state.Current == darner, "Removed custom runner was restored.");
    state.LeaveRunnerPages();
    state.LeaveRunnerPages();
    Check(!state.TryResumeLaunchGame(false), "A regular profile overrode the default Launch Game card.");
    Check(seen.SequenceEqual(["darner", "custom1", "vodka-rdna", "vodka", "victory-bogdy", "darner", null]),
        "Unexpected transitions: " + string.Join(", ", seen));
}

static void CheckCnfNavigation()
{
    var state = new RunnerSelectionState();
    var registry = new RunnerRegistry([]);
    var original = registry.CnfCard(CnfRunner.Original);
    var gimzzy = registry.CnfCard(CnfRunner.Gimzzy);
    state.ShowLaunchGameCard(registry.CnfCard(CnfRunner.Amd));
    state.RestoreOtherRunner([gimzzy, original], original.RunnerId);
    Check(state.LastCnf == CnfRunner.Amd, "A hidden favourite changed the active CNF folder.");

    var changes = new List<CnfRunner?>();
    state.CurrentChanged += () => changes.Add(state.Current?.Cnf);
    state.ShowOtherRunners();
    Check(state.LastCnf == CnfRunner.Original && state.Current?.EmbeddedLogKey == original.RunnerId,
        "Opening Other Runners did not activate the selected CNF folder and console.");
    state.SelectOtherRunner(gimzzy);
    state.RestoreOtherRunner([original, gimzzy], gimzzy.RunnerId);
    Check(state.Current?.Page == RunnerPage.OtherRunners && state.LastCnf == CnfRunner.Gimzzy,
        "Gimzzy opened on the wrong page or kept the previous folder.");
    state.LeaveRunnerPages();
    Check(!state.TryResumeLaunchGame(true), "A pending Gimzzy prompt moved to Launch Game.");
    Check(!state.CanRestoreCard(registry.DefaultLaunchGameCard!, cnfHoldsPage: true)
        && !state.CanRestoreCard(registry.LmbCard, cnfHoldsPage: true)
        && state.CanRestoreCard(gimzzy, cnfHoldsPage: true),
        "Without Vodka profiles the default card could take over a pending Gimzzy prompt.");
    state.ShowOtherRunners();
    Check(state.Current?.EmbeddedLogKey == gimzzy.RunnerId && state.OtherRunnersCard == gimzzy,
        "Returning from Home lost the Gimzzy row or its console.");
    Check(changes.SequenceEqual([CnfRunner.Original, CnfRunner.Gimzzy, null, CnfRunner.Gimzzy]),
        "Restoring the same row reset the CNF panel.");
    Reject(() => state.ShowLaunchGameCard(registry.CnfCard(CnfRunner.Original)));
}

static void CheckResume()
{
    var state = new RunnerSelectionState();
    var registry = new RunnerRegistry([]);
    state.ShowLaunchGameCard(registry.CnfCard(CnfRunner.Amd));
    state.LeaveRunnerPages();
    Check(state.TryResumeLaunchGame(true) && state.Current?.Cnf == CnfRunner.Amd, "Lost a pending CNF prompt.");
    state.ShowLaunchGameCard(registry.LmbCard);
    state.ShowOtherRunners();
    Check(state.Current == null, "Empty Other Runners list showed a card from Launch Game.");
    state.RestoreOtherRunner([registry.FindCard("minixs")!], "vodka");
    Check(state.Current?.RunnerId == "minixs", "Legacy Vodka ID prevented Other Runners from loading.");
    Check(state.TryResumeLaunchGame(false) && state.Current == registry.LmbCard, "Lost the LMB panel.");
    Check(state.LastCnf == CnfRunner.Amd, "LMB changed the previous CNF version.");
    var other = new RunnerSelectionState();
    Check(other.Current == null && other.LastCnf == CnfRunner.Original, "State leaked between windows.");
}

static void CheckInvalidSelection()
{
    var state = new RunnerSelectionState();
    var lmb = new RunnerRegistry([]).LmbCard;
    state.ShowLaunchGameCard(lmb);
    foreach (var id in new[] { "", " ", ReservedRunnerIds.AddCustomItem, "cnf:community", "cnf-community", "lmb", "vodka" })
        Reject(() => state.SelectOtherRunner(RunnerCard.ForProfile(Profile(id))));
    Reject(() => state.ShowLaunchGameCard(RunnerCard.ForProfile(Profile("darner"))));
    Reject(() => RunnerCard.ForProfile(Profile("cnf-original")));
    Reject(() => RunnerCard.ForCnf((CnfRunner)999));
    Check(state.Current == lmb && state.OtherRunnersCard == null, "Rejected card changed the selection.");
}

CheckCards();
CheckStoredIds();
CheckCustomSlots();
CheckRunnerNames();
CheckRegistry();
CheckSetupOrder();
CheckRunnerLists();
CheckSharedCardState();
CheckInstallMethods();
CheckConsoleSelection();
CheckNavigation();
CheckCnfNavigation();
CheckResume();
CheckInvalidSelection();
Console.WriteLine("Runner selection checks passed.");
