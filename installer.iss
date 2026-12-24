[Setup]
AppId={{C97B0F6A-7380-4EF7-A98C-D22590FF56D1}
AppName=IBRA Launcher
AppVersion=1.0.2
AppPublisher=Ibrahim Al-Khazraji / IBRA PROGRAM
AppPublisherURL=https://ibraprogram.netlify.app/
AppSupportURL=https://github.com/ibrata2/ibra-launcher/issues
AppUpdatesURL=https://github.com/ibrata2/ibra-launcher/releases
DefaultDirName={localappdata}\Programs\IBRA Launcher
DefaultGroupName=IBRA Launcher
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
OutputDir=dist
OutputBaseFilename=IBRA-Launcher-Setup-v1.0.2
SetupIconFile=branding\ibra-logo.ico
UninstallDisplayIcon={app}\IbraLauncher.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
LicenseFile=LICENSE
DisableDirPage=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "Create desktop icon"; GroupDescription: "Additional icons:"
[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\IBRA Launcher"; Filename: "{app}\IbraLauncher.exe"
Name: "{autodesktop}\IBRA Launcher"; Filename: "{app}\IbraLauncher.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\IbraLauncher.exe"; Description: "Launch IBRA Launcher"; Flags: nowait postinstall skipifsilent
