// Copyright (c) 2026 Ibrahim Al-Khazraji / IBRA PROGRAM
// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Services;
using AmericasLauncher.Models;

namespace AmericasLauncher;
public partial class MainWindow
{
    private RadioButton? _ibraTrainerPick;
    private Border? _ibraTrainerDetail;
    private TextBlock? _ibraTrainerDescription, _ibraTrainerGuide, _ibraTrainerStatus, _ibraTrainerSubtitle, _ibraTrainerHeading;
    private Button? _ibraTrainerInstall, _ibraTrainerSource;
    private bool _ibraTrainerInstalling;

    // Use the existing native Mods tab, with an independent card and detail.
    private void EnsureIbraTrainerCard()
    {
        if (ModPickIbraNightlife?.Parent is not Panel picks || ModDetailIbraNightlife?.Parent is not Panel details) return;
        if (_ibraTrainerPick == null)
        {
            _ibraTrainerPick = new RadioButton { GroupName = "ModPicks", Style = (Style)FindResource("ModPickCard") };
            var card = new DockPanel();
            var tile = new Border { Style = (Style)FindResource("ModTile"), Background = (System.Windows.Media.Brush)FindResource("Mod.Trainer") };
            tile.Child = new TextBlock { Text = "\uE8D7", Style = (Style)FindResource("ModTileGlyph") };
            DockPanel.SetDock(tile, Dock.Left); card.Children.Add(tile);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = new TextBlock { Text = "IBRA TRAINER", FontWeight = FontWeights.SemiBold };
            title.SetResourceReference(TextBlock.ForegroundProperty, "Text.Heading");
            _ibraTrainerSubtitle = new TextBlock { FontSize = (double)FindResource("Type.Small") };
            _ibraTrainerSubtitle.SetResourceReference(TextBlock.ForegroundProperty, "Text.Secondary");
            text.Children.Add(title); text.Children.Add(_ibraTrainerSubtitle); card.Children.Add(text);
            _ibraTrainerPick.Content = card;
            _ibraTrainerPick.Checked += ModPick_Checked;
            System.Windows.Automation.AutomationProperties.SetAutomationId(_ibraTrainerPick, "ModPickIbraTrainer");
            picks.Children.Insert(picks.Children.IndexOf(ModPickIbraNightlife) + 1, _ibraTrainerPick);

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = "IBRA TRAINER", Style = (Style)FindResource("PanelTitle"), TextWrapping = TextWrapping.Wrap });
            _ibraTrainerDescription = new TextBlock { Style = (Style)FindResource("PageNote"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,8,0,8) };
            stack.Children.Add(_ibraTrainerDescription);
            var buttons = new WrapPanel { Margin = new Thickness(0,12,0,12) };
            _ibraTrainerInstall = new Button { Style = (Style)FindResource("CompactPrimaryButton"), Margin = new Thickness(0,0,8,8) };
            _ibraTrainerSource = new Button { Style = (Style)FindResource("CompactSecondaryButton"), Margin = new Thickness(0,0,8,8) };
            _ibraTrainerInstall.Click += IbraTrainerInstall_Click;
            _ibraTrainerSource.Click += (_,_) => ExternalLink.Open("https://github.com/ibrata2/ibra-launcher/tree/main/mods/ibra-trainer");
            buttons.Children.Add(_ibraTrainerInstall); buttons.Children.Add(_ibraTrainerSource); stack.Children.Add(buttons);
            _ibraTrainerHeading = new TextBlock { Style = (Style)FindResource("CardHeading"), TextWrapping = TextWrapping.Wrap };
            stack.Children.Add(_ibraTrainerHeading);
            _ibraTrainerGuide = new TextBlock { Style = (Style)FindResource("PageNote"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,8,0,8) };
            stack.Children.Add(_ibraTrainerGuide);
            _ibraTrainerStatus = new TextBlock { Style = (Style)FindResource("PanelStatus"), TextWrapping = TextWrapping.Wrap };
            stack.Children.Add(_ibraTrainerStatus);
            _ibraTrainerDetail = new Border { Visibility = Visibility.Collapsed, Padding = new Thickness(24,22,24,22), Child = stack };
            details.Children.Insert(details.Children.IndexOf(ModDetailIbraNightlife) + 1, _ibraTrainerDetail);
        }
        _ibraTrainerSubtitle!.Text = IbraText("Independent F4 trainer · alpha", "تراينر إبرا المستقل · تجريبي");
        _ibraTrainerDescription!.Text = IbraText(
            "Original bilingual IBRA trainer by Ibrahim Al-Khazraji. F4 menu for single-player free roam: player, vehicles, appearance, time and saved locations. Experimental; not a full trainer replacement.",
            "تراينر إبرا الأصلي من إبراهيم الخزرجي، عربي وإنكليزي. قائمة F4 للتجوال الفردي: اللاعب، المركبات، المظهر، الوقت والمواقع المحفوظة. نسخة تجريبية وليست بديلاً كاملاً.");
        _ibraTrainerInstall!.Content = IbraText("Install IBRA TRAINER", "تنصيب IBRA TRAINER");
        _ibraTrainerSource!.Content = IbraText("Source and instructions", "المصدر والتعليمات");
        _ibraTrainerHeading!.Text = IbraText("Installation and destination", "التنصيب ومكان الملفات");
        _ibraTrainerGuide!.Text = IbraText(
            "Close the game and back up your save. Select the runner's actual existing mods folder containing ViceHook 0.31.0+ and ViceMenu. Destination: mods/scripts/ibra-trainer. F4 opens IBRA TRAINER; F12 is the separate ViceMenu/Nightlife menu. If another F4 trainer is installed, deactivate it yourself before play; this installer never changes it. In-game compatibility has not been verified.",
            "أغلق اللعبة واحفظ تقدمك. اختر مجلد mods الفعلي للمشغّل الذي يحتوي ViceHook 0.31.0+ وViceMenu. مكان التنصيب: mods/scripts/ibra-trainer. افتح تراينر إبرا بزر F4، أما F12 فهي قائمة ViceMenu وNightlife المنفصلة. عطّل أي تراينر F4 آخر بنفسك قبل التشغيل؛ هذا المنصّب لا يغيّره. التوافق الفعلي داخل اللعبة غير مؤكد.");
    }

    private void ShowIbraTrainerDetail(object sender)
    {
        if (_ibraTrainerDetail != null)
            _ibraTrainerDetail.Visibility = ReferenceEquals(_ibraTrainerPick, sender) ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void IbraTrainerInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_ibraTrainerInstalling || ModBusy()) { _ibraTrainerStatus!.Text = IbraText("Close the game first.", "أغلق اللعبة أولاً."); return; }
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = IbraText("Choose the actual mods folder", "اختر مجلد المودات الفعلي"), Multiselect = false };
        var runner = _config.SelectedRunnerId;
        var suggested = runner == RunnerIds.Darner && _launchStore.Get(RunnerIds.Darner)?.Env.TryGetValue("DARNER_MODS_DIR", out var custom) == true
            ? custom : (runner == RunnerIds.Darner ? Path.Combine(VictoryHome(), "mods") : ModsDirFor(runner));
        if (!string.IsNullOrWhiteSpace(suggested) && Path.IsPathFullyQualified(suggested) && Directory.Exists(suggested))
            dialog.InitialDirectory = suggested;
        if (dialog.ShowDialog(this) != true) return;
        var root = dialog.FolderName;
        if (LocBox.Show(IbraText("Install experimental IBRA TRAINER in this folder? Only its own script is changed. Close the game and back up your save first.\n", "تنصيب تراينر إبرا التجريبي في هذا المجلد؟ سيغيّر ملفات المود الخاص فقط. أغلق اللعبة واحفظ تقدمك أولاً.\n") + root, "IBRA TRAINER", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _ibraTrainerInstalling = true;
        try
        {
            var destination = await Task.Run(() =>
            {
                if (Process.GetProcessesByName("darner").Length > 0 || Process.GetProcessesByName("vodka").Length > 0 || Process.GetProcessesByName("victory").Length > 0)
                    throw new IOException("Close the running game first.");
                using var pack = Assembly.GetExecutingAssembly().GetManifestResourceStream("Ibra/ibra-trainer.zip") ?? throw new IOException("IBRA TRAINER package not found.");
                return IbraTrainerInstall.Install(root, pack);
            });
            _ibraTrainerStatus!.Text = IbraText("Installed files: ", "تم تثبيت الملفات: ") + destination + "\n" +
                IbraText("In-game test pending. F4 opens the trainer when the compatible hook loads.", "اختبار داخل اللعبة مطلوب. F4 يفتح التراينر عند تحميل الإضافة المتوافقة.");
        }
        catch (Exception ex) { _ibraTrainerStatus!.Text = IbraText("Installation stopped: ", "توقف التنصيب: ") + ex.Message; }
        finally { _ibraTrainerInstalling = false; }
    }
}
