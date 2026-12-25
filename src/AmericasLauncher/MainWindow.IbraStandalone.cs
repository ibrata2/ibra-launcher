// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Services;
using Microsoft.Win32;

namespace AmericasLauncher;

public partial class MainWindow
{
    private void AddIbraStandaloneAppCard()
    {
        var contents = new StackPanel { Margin = new Thickness(20, 14, 20, 14) };
        contents.Children.Add(new TextBlock { Text = "VODKA IBRA — standalone Windows app", Style = (Style)FindResource("PanelTitle"), TextWrapping = TextWrapping.Wrap });
        contents.Children.Add(new TextBlock { Text = "Independent application library. Not a game runner. Choose a destination for its portable EXE.", Style = (Style)FindResource("PageNote"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 12) });
        var install = new Button { Content = "Install VODKA IBRA (portable)", Style = (Style)FindResource("CompactPrimaryButton"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(16, 8, 16, 8) };
        install.Click += InstallIbraStandalone_Click;
        contents.Children.Add(install);
        var card = new Border { Style = (Style)FindResource("FolderListCard"), Margin = new Thickness(0, 0, 0, 12), Child = contents };
        SettingsUpdatesPanel.Children.Insert(2, card);
    }

    private async void InstallIbraStandalone_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button) return;
        var picker = new SaveFileDialog { Title = Localizer.T("Choose VODKA IBRA destination"), FileName = IbraStandaloneInstaller.FileName, Filter = "Windows EXE (*.exe)|*.exe", DefaultExt = ".exe", AddExtension = true, OverwritePrompt = true };
        if (picker.ShowDialog(this) != true) return;
        button.IsEnabled = false;
        button.Content = "Downloading and verifying VODKA IBRA...";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(30));
            await IbraStandaloneInstaller.InstallAsync(http, picker.FileName, cts.Token);
            MessageBox.Show(this, Localizer.T("VODKA IBRA installed and verified. Open the downloaded EXE to use it.") + "\n" + picker.FileName, "VODKA IBRA", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Localizer.T("VODKA IBRA installation failed. Existing files were not replaced.") + "\n" + ex.Message, "VODKA IBRA", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { button.Content = "Install VODKA IBRA (portable)"; button.IsEnabled = true; }
    }
}
