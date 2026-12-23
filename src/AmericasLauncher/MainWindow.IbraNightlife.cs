// IBRA Launcher addition, adapted to upstream WPF APIs. Copyright (c) 2026 Ibrahim Al-Khazraji.
// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

public partial class MainWindow
{
    private const string IbraModUrl = "https://github.com/ibrata2/Ibra-nightlife/releases/tag/v0.1.0-alpha";
    private const string IbraModHash = "670B8382311EFF682A3FA7FAF298474046AFB8CCDC46FE1BF5673A2E87B5A173";
    private static readonly string[] IbraModMembers = ["main.lua", "manifest.ini", "voice/bar1.mp3", "voice/bar2.mp3", "voice/beach1.mp3", "voice/beach2.mp3", "voice/bye1.mp3", "voice/bye2.mp3", "voice/club1.mp3", "voice/club2.mp3", "voice/disco1.mp3", "voice/disco2.mp3"];
    private bool _ibraInstalling;
    private string IbraText(string en, string ar) => Localizer.RightToLeft ? ar : en;
    private void IbraModSource_Click(object sender, RoutedEventArgs e) => ExternalLink.Open("https://github.com/ibrata2/Ibra-nightlife");
    private void IbraModDownload_Click(object sender, RoutedEventArgs e) => ExternalLink.Open(IbraModUrl);
    private void IbraHookSource_Click(object sender, RoutedEventArgs e) => ExternalLink.Open("https://github.com/0x000NULL/vicehook/releases/tag/v0.31.0");
    private static void IbraCheckPath(string path)
    {
        for (DirectoryInfo? dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            if (dir.Exists && ((dir.Attributes & FileAttributes.ReparsePoint) != 0 || dir.LinkTarget != null))
                throw new IOException("Linked folders are not supported: " + dir.FullName);
    }
    private async void IbraModInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_ibraInstalling || ModBusy()) { IbraModStatus.Text = IbraText("Close the game and wait for other operations.","أغلق اللعبة وانتظر انتهاء العمليات الأخرى."); return; }
        var options = new List<(string Name,string Folder)>();
        void Add(string id,string? folder) { if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)) options.Add((BuiltInRunners.TitleFor(id),folder)); }
        Add(RunnerIds.Darner, Path.Combine(VictoryHome(), "mods"));
        Add(RunnerIds.CnfOriginal,CnfModsPath);
        foreach(var id in new[]{RunnerIds.Vodka,RunnerIds.VodkaRdna,RunnerIds.Kovak,RunnerIds.Bogdy,RunnerIds.CnfCommunity,RunnerIds.Lmb,RunnerIds.CnfAmd,RunnerIds.CnfGimzzy,RunnerIds.MiniXs}) Add(id,ModsDirFor(id));
        Add(RunnerIds.Sandbar,Path.Combine(VictoryBasedHome(),"mods"));
        var pick = new ComboBox { MinWidth=390, ItemsSource=options.Select(x=>x.Name+"   ("+x.Folder+")").Append(IbraText("Choose custom mods folder...","اختيار مجلد مودات آخر...")).ToList(), SelectedIndex=0 };
        var confirm = new Button { Content=IbraText("Continue","متابعة"), Style=(Style)FindResource("PatriotBlueButton"), IsDefault=true, Padding=new Thickness(18,8,18,8) };
        var cancel = new Button { Content=IbraText("Cancel","إلغاء"), Style=(Style)FindResource("SecondaryButton"), IsCancel=true, Padding=new Thickness(18,8,18,8) };
        var win=NewDialog("IBRA NIGHTLIFE",640,240); bool ok=false;
        confirm.Click+=(_,_)=>{ok=true;win.Close();};
        var stack=new StackPanel();stack.Children.Add(Txt(IbraText("Select the runner's mods folder. Close the game first.","اختر مجلد مودات المشغّل وأغلق اللعبة أولاً."),14,"Text.Heading")); stack.Children.Add(pick);
        win.Content=DialogLayout(stack,confirm,cancel);win.ShowDialog();if(!ok)return;
        string root;
        if (pick.SelectedIndex>=0 && pick.SelectedIndex<options.Count) root=options[pick.SelectedIndex].Folder;
        else { var folder=new Microsoft.Win32.OpenFolderDialog { Title="IBRA NIGHTLIFE: select mods folder", Multiselect=false }; if(folder.ShowDialog(this)!=true)return;root=folder.FolderName; }
        if (LocBox.Show(IbraText("Install experimental IBRA NIGHTLIFE into this folder? Only its own script folder is changed. Back up game saves and close the game first.\n"+root,"تنصيب النسخة التجريبية في هذا المجلد؟ سيُغيّر مجلد المود فقط. احفظ تقدمك وأغلق اللعبة أولاً.\n"+root),"IBRA NIGHTLIFE",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        _ibraInstalling=true;
        try
        {
            await Task.Run(()=>IbraInstall(root));
            IbraModStatus.Text=IbraText("Installed. Open ViceMenu > Lua mods > IBRA NIGHTLIFE in Story Mode.","تم تجهيز المود. افتح ViceMenu ثم Lua mods ثم IBRA NIGHTLIFE في طور القصة.");
        }
        catch(Exception ex){IbraModStatus.Text=IbraText("Installation stopped: ","توقف التنصيب: ")+ex.Message;}
        finally{_ibraInstalling=false;}
    }
    private static void IbraInstall(string root)
    {
        root=Path.GetFullPath(root);
        if(!Directory.Exists(root) || !Path.GetFileName(root).Equals("mods",StringComparison.OrdinalIgnoreCase))throw new IOException("Select the correct existing mods folder.");
        IbraCheckPath(root);
        foreach(var loader in new[]{"ViceHook.dll","ViceMenu.asi"}) if(!File.Exists(Path.Combine(root,loader)))throw new IOException("ViceHook 0.31.0+ with ViceMenu is required. Use the official download button.");
        var scripts=Path.Combine(root,"scripts");var target=Path.Combine(scripts,"ibra-nightlife"); IbraCheckPath(scripts);IbraCheckPath(target);
        using var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("Ibra/nightlife.zip")??throw new IOException("Bundled mod not found.");
        using var memory=new MemoryStream();data.CopyTo(memory);if(memory.Length>1024*1024 || Convert.ToHexString(SHA256.HashData(memory.ToArray()))!=IbraModHash)throw new IOException("Bundled mod checksum mismatch.");memory.Position=0;
        using var z=new ZipArchive(memory,ZipArchiveMode.Read);
        Directory.CreateDirectory(scripts); var unique=Guid.NewGuid().ToString("N");var stage=Path.Combine(scripts,".ibra-stage-"+unique);var backup=Path.Combine(scripts,".ibra-backup-"+unique);
        Directory.CreateDirectory(stage);bool moved=false;try
        {
            foreach(var member in IbraModMembers)
            {
                var name="scripts/ibra-nightlife/"+member;var matching=z.Entries.Where(x=>x.FullName==name).ToArray();if(matching.Length!=1 || matching[0].Length>512*1024)throw new IOException("Invalid mod member: "+name);
                var destination=Path.Combine(stage,member.Replace('/',Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var input=matching[0].Open(); using var output=new FileStream(destination,FileMode.CreateNew);input.CopyTo(output);if(output.Length!=matching[0].Length)throw new IOException("Incomplete ZIP member.");
            }
            var store=Path.Combine(target,"store.json");if(File.Exists(store)){var file=new FileInfo(store);if((file.Attributes&FileAttributes.ReparsePoint)!=0 || file.LinkTarget!=null)throw new IOException("Linked save file is not supported."); File.Copy(store,Path.Combine(stage,"store.json"));}
            if(Directory.Exists(target)){ Directory.Move(target,backup);moved=true; }
            Directory.Move(stage,target);
        }
        catch {if(moved&&!Directory.Exists(target))Directory.Move(backup,target);throw;}
        finally { if(Directory.Exists(stage)) { try{Directory.Delete(stage,true);}catch{} } }
    }
}
