// SPDX-License-Identifier: GPL-2.0-only
using System.IO;
using System.Windows;

namespace AmericasLauncher;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            e.Handled = true;
            // An error in a button's code (a file in use, a full disk) must not close the launcher while a game or a
            // download is running: it is logged and shown, and the launcher stays open. It still closes when the
            // window never came up, or when errors keep coming, since then nothing useful is left to keep open.
            var now = DateTime.UtcNow;
            _recentErrors.RemoveAll(t => now - t > TimeSpan.FromSeconds(30));
            _recentErrors.Add(now);
            var canContinue = MainWindow is { IsLoaded: true } && _recentErrors.Count <= 3;
            ReportCrash(e.Exception, closing: !canContinue);
            if (!canContinue) Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportCrash(e.ExceptionObject as Exception);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Started by the self-updater: wait for the old version to exit, then delete the files it left behind.
        Services.LauncherUpdateService.FinishUpdate(e.Args);
        if (Services.Paths.IsPortable)
        {
            try
            {
                Directory.CreateDirectory(Services.Paths.Root);
                using var probe = new FileStream(Path.Combine(Services.Paths.Root, Path.GetRandomFileName()),
                    FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Services.LocBox.Show("Portable mode needs a writable folder. Move the launcher to a folder you can write to."
                    + "\n\n" + Services.Paths.Root + "\n" + ex.Message, "IBRA Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
                return;
            }
        }
        // Migrate once before the window, services or shortcut handler use runner IDs.
        var args = e.Args;
        var profiles = Services.ConfigService.LoadProfiles();
        var startup = Services.RunnerIdMigration.Run(Services.Paths.Root, profiles, args);
        Services.ThemeService.Apply(startup.Config.Theme);
        Exit += (_, _) => Services.ThemeService.Shutdown();
        base.OnStartup(e);
        var window = new MainWindow(startup, profiles, args);
        window.AddLiveSubtitlesButton();
        window.Show();
    }

    private readonly List<DateTime> _recentErrors = new();

    private static void ReportCrash(Exception? ex, bool closing = true)
    {
        var text = ex?.ToString() ?? "Unknown error";
        try
        {
            var dir = Services.Paths.Root;
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "crash.log"), DateTime.Now + Environment.NewLine + text);
        }
        catch { /* logging must never crash the app */ }

        if (closing)
            Services.LocBox.Show(text, "IBRA Launcher crashed", MessageBoxButton.OK, MessageBoxImage.Error);
        else
            Services.LocBox.Show(
                Services.Localizer.T("Something went wrong. The launcher stays open; restart it if it does not behave as expected. The details are also in crash.log.")
                + "\n\n" + text,
                "IBRA Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
