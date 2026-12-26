// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// IBRA Darner and IBRA Vodka: cards of their own that start the Darner and Vodka already installed on this PC.
/// Each has its own launch options, play time, log and shortcut. IBRA Darner passes its launch options to
/// darner.exe, so a chosen saves folder (DARNER_DATA_DIR) or mods folder (DARNER_MODS_DIR) reaches the game.
/// </summary>
public partial class MainWindow
{
    private string? EngineExeFor(string engineId) => engineId switch
    {
        RunnerIds.Darner => DarnerExe,
        RunnerIds.Vodka => RuntimeVodkaProfile() is { } vodka ? RunnerService.ExePath(vodka) : null,
        _ => null
    };

    private RunnerProfile? EngineOf(RunnerProfile profile) => _runnerRegistry.FindProfile(profile.Definition.EngineId);

    private void ApplySharedEngineButtons(RunnerProfile profile)
    {
        InstallButton.Content = profile.Definition.EngineId == RunnerIds.Darner ? "Open Darner card" : "Open Vodka card";
        InstallButton.ToolTip = "This runner uses the engine of the original card. Install and update it there.";
    }

    private Task OpenEngineCardAsync(RunnerProfile profile)
    {
        if (_runnerRegistry.FindCard(profile.Definition.EngineId) is { } card) OpenRunnerCard(card);
        return Task.CompletedTask;
    }

    private async Task<bool> PrepareSharedEngineAsync(RunnerProfile profile)
    {
        if (RunnerInstalled(profile)) return true;
        if (EngineOf(profile) is { } engine && InstallerFor(engine).PrepareSetup is { } prepare)
            return await prepare() && RunnerInstalled(profile);
        _runnerLogs.Get(profile.Id).Write("Install the engine from its original card first.");
        return false;
    }

    private async Task CheckSharedEngineAsync(RunnerProfile profile)
    {
        if (EngineOf(profile) is { } engine) await CheckProfileUpdatesAsync(engine);
        await RefreshVersionAsync();
    }

    private string IbraVodkaDataFolder() =>
        (_runnerRegistry.FindProfile(RunnerIds.IbraVodka) is { } profile ? VodkaDataHome(profile) : null)
        ?? Path.Combine(RunnerService.IbraVodkaRoot, "data");
}
