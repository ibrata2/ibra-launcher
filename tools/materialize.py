"""Reconstruct the complete IBRA fork from a pinned public GPL source checkout."""
from pathlib import Path
import sys,re,shutil,subprocess,hashlib,json
root=Path(sys.argv[1]).resolve(); up=Path(sys.argv[2]).resolve();src=root/'src/AmericasLauncher'
assert subprocess.check_output(['git','-C',str(up),'rev-parse','HEAD'],text=True).strip()=='72274daff89dab5fd72643f11042f8d9c1f81e4d'
for folder in ['src','release-notes','tests','docs','assets','readme']:
 shutil.copytree(up/folder,root/folder,dirs_exist_ok=True)
for name in ['LICENSE','CONTRIBUTING.md']:
 shutil.copyfile(up/name,root/name)
shutil.copyfile(up/'README.md',root/'UPSTREAM-README.md')
# Preserve namespace, project filename, runner IDs and all upstream notices. Change UI, data identity and own update endpoints only.
for p in src.rglob('*'):
 if p.suffix not in ['.cs','.xaml']:continue
 t=p.read_text(encoding='utf-8-sig')
 t=t.replace('Americas Launcher','IBRA Launcher').replace('AmericasLauncher.exe','IbraLauncher.exe').replace('/AmericasLauncher;component/','/IbraLauncher;component/').replace('"AmericasLauncher"','"IbraLauncher"').replace('"AmericasLauncherUpdate"','"IbraLauncherUpdate"')
 if p.name=='LauncherUpdateService.cs':
  t=t.replace('"isaac-btw/AmericasLauncher"','"ibrata2/ibra-launcher"').replace('https://git.gtahub.st/api/v1/repos/github/isaac-btw--AmericasLauncher/releases/latest','https://api.github.com/repos/ibrata2/ibra-launcher/releases/latest').replace('AmericasLauncher-','IbraLauncher-')
  t=re.sub(r'private static bool UsesMirror\(Exception ex\) => ex switch\s*\{.*?\};','private static bool UsesMirror(Exception ex) => false;',t,flags=re.S)
 if p.name=='MainWindow.xaml.cs':t=t.replace('https://github.com/isaac-btw/AmericasLauncher','https://github.com/ibrata2/ibra-launcher')
 if p.name=='GamePaths.cs':t=t.replace('{ "IbraLauncher.exe",','{ "IbraLauncher.exe", "AmericasLauncher.exe",')
 if p.name=='AppConfig.cs':t=t.replace('public string Language { get; set; } = "en";', 'public string Language { get; set; } = "ar";')
 if p.name=='Localizer.Ar.cs':
  t=t.replace('IBRA Launcher ||| IBRA Launcher','IBRA Launcher ||| إبرا لانشر')
  t=t.replace('""";\n}', 'Exclusive IBRA Mods ||| مودات إبرا الخاصة\nIBRA NIGHTLIFE — Business mod (experimental) ||| إبرا نايت لايف — مود المشاريع (تجريبي)\nInstall bundled mod ||| تنصيب المود المدمج\nDownload release ||| تحميل الإصدار\nSource code ||| الكود المصدري\nGet required ViceHook ||| تحميل ViceHook المطلوب\nDeveloped and customized by Ibrahim Al-Khazraji ||| برمجة وتطوير وتخصيص إبراهيم الخزرجي\nIBRA NIGHTLIFE adds four businesses, Iraqi voices and configurable guest clothing. The bundled alpha requires ViceHook 0.31.0+ and ViceMenu. Live runner compatibility is not yet verified. ||| يضيف المود أربعة مشاريع وأصواتاً عراقية وملابس زبائن قابلة للتخصيص. يتطلب الإصدار التجريبي ViceHook 0.31.0+ وViceMenu. التوافق داخل اللعبة لم يُختبر بعد.\n""";\n}')
 if p.name=='MainWindow.ModsTabs.cs': t=t.replace('(ModPickX3Gps, ModDetailX3Gps),','(ModPickX3Gps, ModDetailX3Gps), (ModPickIbraNightlife, ModDetailIbraNightlife),')
 if p.name=='MainWindow.xaml':
  # WPF resource paths remain relative and the actual assets are original IBRA artwork.
  t=t.replace('Opacity="0.18" IsHitTestVisible="False" Visibility="Collapsed"', 'Opacity="0.18" IsHitTestVisible="False" Visibility="Visible"')
  t=t.replace('<TextBlock x:Name="SidebarVersionText"', '<TextBlock Text="Developed and customized by Ibrahim Al-Khazraji" TextWrapping="Wrap" FontSize="10" Foreground="{DynamicResource Text.Secondary}"/>\n                                <TextBlock x:Name="SidebarVersionText"')
  # Add to original native Mods page, not a web link or placeholder.
  card='''<RadioButton x:Name="ModPickIbraNightlife" GroupName="ModPicks" Style="{StaticResource ModPickCard}" Checked="ModPick_Checked"><DockPanel><Border DockPanel.Dock="Left" Style="{StaticResource ModTile}" Background="{StaticResource Mod.Trainer}"><TextBlock Text="&#xE80F;" Style="{StaticResource ModTileGlyph}"/></Border><StackPanel VerticalAlignment="Center"><TextBlock Text="IBRA NIGHTLIFE" FontWeight="SemiBold" Foreground="{DynamicResource Text.Heading}"/><TextBlock Text="Exclusive IBRA Mods" Foreground="{DynamicResource Text.Secondary}" FontSize="{StaticResource Type.Small}"/></StackPanel></DockPanel></RadioButton>'''
  pos='<RadioButton x:Name="ModPickViceX"';assert t.count(pos)==1;t=t.replace(pos,card+'\n                                    '+pos)
  detail='''<Border x:Name="ModDetailIbraNightlife" Visibility="Collapsed" Padding="24,22,24,22"><StackPanel><TextBlock Text="IBRA NIGHTLIFE — Business mod (experimental)" Style="{StaticResource PanelTitle}" TextWrapping="Wrap"/><TextBlock Text="IBRA NIGHTLIFE adds four businesses, Iraqi voices and configurable guest clothing. The bundled alpha requires ViceHook 0.31.0+ and ViceMenu. Live runner compatibility is not yet verified." Style="{StaticResource PageNote}" TextWrapping="Wrap" Margin="0,8"/><WrapPanel Margin="0,12"><Button Content="Install bundled mod" Click="IbraModInstall_Click" Style="{StaticResource CompactPrimaryButton}" Margin="0,0,8,8"/><Button Content="Download release" Click="IbraModDownload_Click" Style="{StaticResource CompactSecondaryButton}" Margin="0,0,8,8"/><Button Content="Source code" Click="IbraModSource_Click" Style="{StaticResource CompactSecondaryButton}" Margin="0,0,8,8"/><Button Content="Get required ViceHook" Click="IbraHookSource_Click" Style="{StaticResource CompactSecondaryButton}" Margin="0,0,8,8"/></WrapPanel><TextBlock x:Name="IbraModStatus" Style="{StaticResource PanelStatus}" TextWrapping="Wrap"/></StackPanel></Border>'''
  pos='<Border x:Name="ModDetailViceX"';assert t.count(pos)==1;t=t.replace(pos,detail+'\n                                        '+pos)
 p.write_text(t,encoding='utf-8')
proj=src/'AmericasLauncher.csproj';t=proj.read_text(encoding='utf-8');t=t.replace('<AssemblyName>AmericasLauncher</AssemblyName>','<AssemblyName>IbraLauncher</AssemblyName>\n    <Product>IBRA Launcher</Product>\n    <Company>IBRA PROGRAM</Company>\n    <Authors>Americas Launcher contributors; Ibrahim Al-Khazraji (IBRA fork)</Authors>');t=t.replace('<Resource Include="assets\\logo.png" />','<Resource Include="assets\\logo.png" />\n    <EmbeddedResource Include="assets\\nightlife.zip" LogicalName="Ibra/nightlife.zip" />\n    <Resource Include="assets\\tigris.jpg" />');proj.write_text(t,encoding='utf-8')
for orig,dest in [('logo.png','logo.png'),('ibra-logo.ico','americas-logo.ico'),('baghdad.jpg','background.jpg'),('tigris.jpg','tigris.jpg')]:shutil.copyfile(root/'branding'/orig,src/'assets'/dest)
shutil.copyfile(root/'overlay/nightlife.zip',src/'assets/nightlife.zip');shutil.copyfile(root/'overlay/MainWindow.IbraNightlife.cs',src/'MainWindow.IbraNightlife.cs')
assert hashlib.sha256((src/'assets/nightlife.zip').read_bytes()).hexdigest()=='670b8382311eff682a3fa7faf298474046afb8ccdc46fe1bf5673a2e87b5a173'
# Source catalog remains identical to upstream. No game or console SDK packages are copied.
a=json.loads((src/'Data/runners.json').read_text(encoding='utf-8'));print('Runner catalog entries:',len(a) if isinstance(a,list) else list(a))
print('Materialized source from',up)
# Replace upstream optional cover art with original IBRA background.
cover=src/'assets/covers'
for file in cover.glob('cover.*'):
 if file.is_file(): file.unlink()
shutil.copyfile(root/'branding/tigris.jpg',cover/'cover.jpg')
# Keep only Arabic and English in the user-facing selector, preserve localized sources upstream.
p=src/'MainWindow.xaml';s=p.read_text(encoding='utf-8');start=s.index('<ComboBox x:Name="LanguageBox"');end=s.index('</ComboBox>',start);part=s[start:end];part=re.sub(r'^\s*<ComboBoxItem Tag="(?!en"|ar")[^\n]+\n','',part,flags=re.M);s=s[:start]+part+s[end:];p.write_text(s,encoding='utf-8')
# Local file tests check source identity and the actual mod payload.
import xml.etree.ElementTree as ET,zipfile
ET.parse(src/'MainWindow.xaml');ET.parse(src/'AmericasLauncher.csproj')
with zipfile.ZipFile(src/'assets/nightlife.zip') as z: assert z.testzip() is None
