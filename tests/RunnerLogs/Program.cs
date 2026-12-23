// SPDX-License-Identifier: GPL-2.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using AmericasLauncher;
using AmericasLauncher.Controls;
using AmericasLauncher.Models;
using AmericasLauncher.Services;
using RunnerPrimaryAction = AmericasLauncher.MainWindow.RunnerPrimaryAction;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CheckKeys();
        LoadConsoleResources();
        CheckConsoleLocalization();
        CheckInputRouting();
        CheckDraftRestoration();
        CheckBackgroundPrompts();
        CheckCustomSlotReuse();
        CheckUndoIsolation();
        CheckSwitching("darner", "revictory", "minixs");
        CheckSwitching("vodka-rdna", "vodka", "victory-bogdy");
        CheckSwitching("cnf-community", "cnf-amd", "cnf-gimzzy");
        CheckSession();
        CheckSessionPlayLock();
        CheckConcurrentWriters();
        CheckBounds();
        CheckLateWritesAfterSlotReuse();
        Console.WriteLine("Runner log isolation, rendering, export, session, concurrency and retention checks passed.");
    }

    private static void CheckKeys()
    {
        var registry = new RunnerRegistry([]);
        var logs = new RunnerLogService();
        foreach (var alias in new[] { "cnf:original", "original-cnf", "larpcity", "larp-amd", "gimzzy", "cnf:lmb" })
        {
            var id = RunnerIdMigration.FromShortcut(alias);
            var card = registry.FindCard(id) ?? throw new Exception("Missing card for " + alias);
            Check(card.EmbeddedLogKey == id, "Shortcut and panel logs differ for " + alias);
            if (registry.FindProfile(id) is { } row)
                Check(ReferenceEquals(logs.Get(RunnerCard.ForProfile(row).EmbeddedLogKey!), logs.Get(id)),
                    "Other Runners and Launch Game must share this runner's console.");
        }
        Check(RunnerIdMigration.FromShortcut("nvidia") == "darner", "Old Darner shortcuts must share a console.");
        Check(!ReferenceEquals(logs.Get("amd"), logs.Get("cnf-amd")), "A custom profile shares a CNF console.");
    }

    private static void LoadConsoleResources()
    {
        var app = new Application();
        foreach (var theme in new[] { "DarkColors", "ModernTheme" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"/AmericasLauncher;component/Themes/{theme}.xaml", UriKind.Relative)
            });
    }

    private static void CheckConsoleLocalization()
    {
        var console = new RunnerConsole();
        var log = new RunnerLog("cnf-community");
        console.BindLog(log);
        // Deliberately use words that also appear in the UI dictionaries.
        log.Write("Close");
        console.SetPromptFor(log, "Install");
        console.Input.Text = "Send";
        Check(Render(console.LogBox) == "Close", "Missing console output before language switch.");

        string[] languages =
        [
            Localizer.Arabic, Localizer.Catalan, Localizer.Dutch, Localizer.French, Localizer.Galician,
            Localizer.German, Localizer.Italian, Localizer.Persian, Localizer.Polish, Localizer.Portuguese,
            Localizer.Romanian, Localizer.Russian, Localizer.SimplifiedChinese, Localizer.Spanish,
            Localizer.Thai, Localizer.TraditionalChinese, Localizer.Turkish, Localizer.Ukrainian,
            Localizer.English
        ];
        foreach (var language in languages)
        {
            Localizer.SetLanguage(language);
            Localizer.Apply(console);
            var send = Localizer.T("Send");
            var export = Localizer.T("Copy or save log");
            if (language != Localizer.English)
                Check(send != "Send" && export != "Copy or save log", $"Missing console labels in {language}.");
            Check(Equals(console.SendButton.Content, send) && Equals(console.ExportButton.ToolTip, export),
                $"Stale console labels after switching to {language}.");
            Check(console.Prompt.Text == "Install" && console.Input.Text == "Send",
                $"A command or prompt was translated in {language}.");
            Check(Render(console.LogBox) == "Close" && console.LogBox.Snapshot() == "Close",
                $"Runner output changed in {language}.");
        }
    }

    private static void CheckInputRouting()
    {
        var console = new RunnerConsole();
        var logs = new RunnerLogService();
        (string Key, string Text) sent = default;
        string? exported = null;
        console.SendRequested += (key, text) => sent = (key, text);
        console.ExportRequested += log => exported = log.RunnerKey;
        foreach (var key in new[] { "cnf-community", "lmb", "darner", "revictory", "vodka" })
        {
            console.BindLog(logs.Get(key));
            console.Input.Text = "answer";
            console.SendButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            console.ExportButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(sent == (key, "answer"), $"Input missed {key}.");
            Check(exported == key, $"Export missed {key}.");
            Check(console.Input.Text == "", $"Sending did not clear the input for {key}.");
        }
    }

    private static void CheckDraftRestoration()
    {
        var console = new RunnerConsole();
        var community = new RunnerLog("cnf-community");
        var darner = new RunnerLog("darner");
        console.BindLog(community);
        console.Input.Text = "CNF draft";
        console.BindLog(community);
        Check(console.Input.Text == "CNF draft", "Refreshing the same card lost its draft.");

        console.BindLog(darner);
        Check(console.Input.Text == "", "CNF input leaked into Darner.");
        console.Input.Text = "Darner draft";
        console.BindLog(null);
        console.BindLog(community);
        Check(console.Input.Text == "CNF draft", "Returning to CNF lost its draft.");
        console.SendButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        console.BindLog(darner);
        Check(console.Input.Text == "Darner draft", "Sending a CNF command cleared Darner's draft.");
        console.BindLog(community);
        Check(console.Input.Text == "", "Sent input reappeared.");
    }

    private static void CheckBackgroundPrompts()
    {
        var console = new RunnerConsole();
        var community = new RunnerLog("cnf-community");
        var amd = new RunnerLog("cnf-amd");
        console.BindLog(amd);
        console.SetPromptFor(amd, "Continue?");
        console.SetPromptFor(community, "Choose a version");
        console.BindLog(amd);
        Check(console.Prompt.Text == "Continue?", "A background prompt replaced the active question.");

        console.BindLog(community);
        Check(console.Prompt.Text == "Choose a version" && console.Prompt.Visibility == Visibility.Visible,
            "The question posted in the background was not restored.");
        console.BindLog(amd);
        console.SetPromptFor(community, "");
        Check(console.Prompt.Text == "Continue?", "Clearing a background prompt affected the active question.");
        console.BindLog(community);
        Check(console.Prompt.Visibility == Visibility.Collapsed, "A completed question reappeared.");
    }

    private static void CheckCustomSlotReuse()
    {
        var console = new RunnerConsole();
        var logs = new RunnerLogService();
        var old = logs.Get("custom");
        console.BindLog(old);
        console.Input.Text = "previous runner";
        logs.Remove("custom");
        console.BindLog(logs.Get("custom"));
        console.SetPromptFor(old, "Old question");
        Check(console.Input.Text == "" && console.Prompt.Visibility == Visibility.Collapsed,
            "A reused custom slot inherited another runner's input.");
    }

    private static void CheckUndoIsolation()
    {
        var console = new RunnerConsole();
        console.BindLog(new RunnerLog("darner"));
        // WPF needs a laid-out text box to record the edit in its undo history.
        console.Measure(new Size(720, 300));
        console.Arrange(new Rect(0, 0, 720, 300));
        console.Input.Text = "private draft";
        console.Input.BeginChange();
        console.Input.SelectAll();
        console.Input.SelectedText = "";
        console.Input.EndChange();
        Check(console.Input.CanUndo, "The undo fixture did not record the cleared text.");
        console.BindLog(new RunnerLog("minixs"));
        console.Input.Undo();
        Check(console.Input.Text == "", "Undo restored another runner's draft.");
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private static string Render(AnsiLogBox view)
    {
        while (view.RenderNextBatch()) { }
        return new TextRange(view.Document.ContentStart, view.Document.ContentEnd).Text.TrimEnd('\r', '\n');
    }

    private static void CheckSwitching(string building, string other, string empty)
    {
        var logs = new RunnerLogService();
        var write = logs.WriterFor(building);
        var card = new AnsiLogBox();
        card.BindLog(logs.Get(building));
        write("\x1b[31mfirst\x1b[0m");
        Check(Render(card) == "first", "Missing first line.");

        logs.Get(other).Write("other");
        card.BindLog(logs.Get(other));
        Check(card.RunnerKey == other, "Export still identifies the previous runner.");
        Task.Run(() => write("background")).Wait();
        Check(Render(card) == "other" && card.Snapshot() == "other", "Background output leaked to another runner.");
        card.BindLog(logs.Get(empty));
        Check(Render(card) == "" && card.Snapshot() == "", "An empty runner inherited the previous document.");

        card.BindLog(logs.Get(building));
        write("end");
        var expected = string.Join(Environment.NewLine, "first", "background", "end");
        Check(card.Snapshot() == expected, "Export missed pending lines or included ANSI control codes.");
        Check(Render(card) == expected, "Switching back lost or duplicated lines.");
        var first = (Paragraph)card.Document.Blocks.FirstBlock;
        Check(first.Inlines.FirstInline?.Foreground is SolidColorBrush brush && brush.Color.R > brush.Color.G,
            "ANSI colour lost when rebuilding a document.");
        Check(!card.BindLog(logs.Get(building.ToUpperInvariant())), "Rebinding the same runner reset its view.");
    }

    private static void CheckSession()
    {
        var log = new RunnerLog("vodka-rdna");
        var card = new AnsiLogBox();
        var session = new AnsiLogBox();
        card.BindLog(log);
        for (var i = 0; i < 250; i++) log.Write(i.ToString());
        session.BindLog(log, 200);
        Check(card.RenderNextBatch(), "Card had no pending lines.");
        log.Write("250");
        var expected = string.Join(Environment.NewLine, Enumerable.Range(50, 201));
        Check(Render(session) == expected && session.Snapshot() == expected, "Wrong session history or duplicate lines.");
        Check(Render(card) == string.Join(Environment.NewLine, Enumerable.Range(0, 251)), "Session consumed card output.");
        card.BindLog(new RunnerLog("vodka"));
        Check(session.RunnerKey == "vodka-rdna" && card.RunnerKey == "vodka", "Switching cards changed the session export owner.");
    }

    private static void CheckSessionPlayLock()
    {
        var button = new Button { Content = "■  Play" };
        var wrapper = new Border { Child = button };
        MainWindow.ApplyPlayLock(wrapper, true, RunnerPrimaryAction.Play);
        Check(!wrapper.IsEnabled && wrapper.ToolTip != null, "A stop icon unlocked a second launch.");

        button.Content = new TextBlock { Text = "Stop" };
        MainWindow.ApplyPlayLock(wrapper, true, RunnerPrimaryAction.Stop);
        Check(wrapper.IsEnabled && wrapper.ToolTip == null, "Stop required a specific caption or icon.");

        button.IsEnabled = false;
        MainWindow.ApplyPlayLock(wrapper, true, RunnerPrimaryAction.Stop);
        Check(!button.IsEnabled, "Refreshing the session lock enabled a second Stop.");

        MainWindow.ApplyPlayLock(wrapper, true, RunnerPrimaryAction.Install);
        Check(!wrapper.IsEnabled, "Switching to an uninstalled runner left the primary action unlocked.");
        MainWindow.ApplyPlayLock(wrapper, false, RunnerPrimaryAction.Install);
        Check(wrapper.IsEnabled && wrapper.ToolTip == null, "The session lock survived the end of the game.");
    }

    private static void CheckConcurrentWriters()
    {
        var logs = new RunnerLogService();
        Parallel.For(0, 2_000, i => logs.Get(i % 2 == 0 ? "a" : "b").Write(i.ToString()));
        foreach (var key in new[] { "a", "b" })
        {
            var numbers = logs.Get(key).Read(0).Lines.Select(int.Parse).Order();
            Check(numbers.SequenceEqual(Enumerable.Range(0, 2_000).Where(i => i % 2 == (key == "a" ? 0 : 1))),
                "Concurrent writes crossed runners or lost messages.");
        }
    }

    private static void CheckBounds()
    {
        var log = new RunnerLog("custom");
        var view = new AnsiLogBox();
        view.BindLog(log);
        log.Write("old");
        Check(Render(view) == "old", "Missing initial history.");
        for (var i = 0; i < 5_000; i++) log.Write(i.ToString());
        var retained = log.Read(0).Lines;
        Check(retained.Length is > 0 and <= 2_500 && retained[^1] == "4999", "Line limit lost the newest output.");
        Check(Render(view) == string.Join(Environment.NewLine, retained), "A slow view did not catch up after a trim.");
        log.Write(new string('x', 300_000) + "tail");
        log.Write(new string('y', 120_000) + "last");
        var lines = log.Read(0).Lines;
        Check(lines.Sum(s => s.Length + 1) <= 200_000 && lines[^1].EndsWith("last"), "Character limit failed.");
        Check(Render(view) == view.Snapshot(), "Rendered and exported logs diverged after trimming.");
    }

    private static void CheckLateWritesAfterSlotReuse()
    {
        var logs = new RunnerLogService();
        var old = logs.WriterFor("custom2");
        old("before removal");
        logs.Remove("custom2");
        var current = logs.Get("custom2");
        current.Write("new");
        old("late callback");
        Check(current.Read(0).Lines is ["new"], "A removed custom runner wrote to the new slot.");
    }
}
