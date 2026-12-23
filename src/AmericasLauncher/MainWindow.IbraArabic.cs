// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Services;
namespace AmericasLauncher;

public partial class MainWindow
{
    private void IbraEnmaArabic_Click(object sender, RoutedEventArgs e) => ExternalLink.Open("https://enmaworld.com/translations/grand-theft-auto-vi/");
    private void IbraEnmaRelease_Click(object sender, RoutedEventArgs e) => ExternalLink.Open("https://git.gtahub.st/enma/gta6-arabic/releases");
    private void IbraTetnArabic_Click(object sender, RoutedEventArgs e) => ExternalLink.Open("https://github.com/Tetn5/GTA6-Arabic/releases/tag/v0.8");
    private void IbraTrainerRelease_Click(object sender, RoutedEventArgs e) => ExternalLink.Open("https://github.com/DracoZs/ViceX/releases");
    private void IbraImportTrainerArabic_Click(object sender, RoutedEventArgs e)
    {
        if (ModBusy() || _ibraInstalling) { IbraArabicTrainerStatus.Text = IbraText("Close the game and wait for other operations.", "أغلق اللعبة وانتظر العمليات الأخرى."); return; }
        var options=ViceXTargets().Where(t=>File.Exists(Path.Combine(t.ModsFolder,"vicex.dll")) && Directory.Exists(Path.Combine(t.ModsFolder,"vicex"))).ToList();
        var pick=new ComboBox { MinWidth=390, ItemsSource=options.Select(t=>t.Runner.Title+"   ("+t.ModsFolder+")").Append(IbraText("Choose existing mods folder...", "اختيار مجلد المودات الموجود...")).ToList(), SelectedIndex=0 };
        var ok=new Button { Content=IbraText("Continue","متابعة"), Style=(Style)FindResource("PatriotBlueButton"), IsDefault=true, Padding=new Thickness(18,8,18,8) };
        var cancel=new Button { Content=IbraText("Cancel","إلغاء"), Style=(Style)FindResource("SecondaryButton"), IsCancel=true, Padding=new Thickness(18,8,18,8) };
        var win=NewDialog(IbraText("F4 Arabic language","تعريب F4"),640,260); bool accepted=false;
        ok.Click+=(_,_)=>{accepted=true;win.Close();};
        var stack=new StackPanel();
        stack.Children.Add(Txt(IbraText("Close the game; choose the mod folder.","أغلق اللعبة واختر مجلد المودات."),14,"Text.Heading"));stack.Children.Add(pick);
        win.Content=DialogLayout(stack,ok,cancel);win.ShowDialog();if(!accepted)return;
        string root;
        if(pick.SelectedIndex>=0 && pick.SelectedIndex<options.Count)root=options[pick.SelectedIndex].ModsFolder;
        else{var select=new Microsoft.Win32.OpenFolderDialog { Title=IbraText("Select existing mods folder","اختر مجلد المودات الموجود"), Multiselect=false };if(select.ShowDialog(this)!=true)return;root=select.FolderName;}
        var file=new Microsoft.Win32.OpenFileDialog { Title=IbraText("Select Arabic language file","اختر ملف اللغة العربية"), Filter="Arabic text (*.txt)|*.txt", CheckFileExists=true, Multiselect=false };
        if(file.ShowDialog(this)!=true)return;
        if(LocBox.Show(IbraText("Install this language file? Close the game first. Existing language is backed up.\n"+root,"تنصيب ملف اللغة؟ أغلق اللعبة أولاً. سيتم حفظ نسخة من اللغة السابقة.\n"+root),"IBRA",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        try{
            var count=TrainerLanguageImport.Apply(root,file.FileName);
            IbraArabicTrainerStatus.Text=IbraText($"Installed {count} entries. Open F4 > Settings > Language and select Arabic.",$"تم تنصيب {count} نصاً. افتح F4 ثم الإعدادات ثم اللغة واختر العربية.");
        }catch(Exception ex){IbraArabicTrainerStatus.Text=IbraText("Installation stopped: ","توقف التنصيب: ")+ex.Message;}
    }
}
