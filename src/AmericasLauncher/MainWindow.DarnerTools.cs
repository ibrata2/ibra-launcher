// SPDX-License-Identifier: GPL-2.0-only
using System.IO;
using System.Windows;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// Darner's own download commands (darner get-dlss, darner get-fsr) and the settings file, from the Darner page.
/// </summary>
public partial class MainWindow
{
    private void NvGetDlss_Click(object sender, RoutedEventArgs e) => RunDarnerCommand("get-dlss");

    private void NvGetFsr_Click(object sender, RoutedEventArgs e) => RunDarnerCommand("get-fsr");

    /// <summary>Runs "darner.exe &lt;command&gt;" in its own window, which stays open after it finishes.</summary>
    private void RunDarnerCommand(string command)
    {
        if (!DarnerInstalled)
        {
            LocBox.Show("Install darner.exe first (Install last or Install old).", BuiltInRunners.Darner.Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/k \"\"{DarnerExe}\" {command}\"")
            {
                UseShellExecute = true,
                WorkingDirectory = _config.DarnerFolder
            });
        }
        catch (Exception ex)
        {
            LocBox.Show("Could not start darner.exe: " + ex.Message, BuiltInRunners.Darner.Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NvOpenSettingsTxt_Click(object sender, RoutedEventArgs e)
    {
        var path = NvSettingsPath();
        if (!File.Exists(path))
        {
            LocBox.Show("darner-settings.txt does not exist yet. Start Darner once: the game creates it.", BuiltInRunners.Darner.Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LocBox.Show("Could not open the file: " + ex.Message, BuiltInRunners.Darner.Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
