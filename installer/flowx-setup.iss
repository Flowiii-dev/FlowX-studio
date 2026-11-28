#define AppName "FlowX"
#define AppVersion "1.2.6"
[Setup]
AppId={{6ECA7A4B-FA3C-4D47-B702-6F6ADAE8D426}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=FlowX Studio
DefaultDirName={localappdata}\Programs\FlowX
DefaultGroupName=FlowX
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=C:\Users\lulik\Documents\Codex\2026-11-27\po-kat-extra\outputs
OutputBaseFilename=flowx-setup
SetupIconFile=..\Resources\Logos\Icon-Ember.ico
UninstallDisplayIcon={app}\FlowX.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
Uninstallable=yes
UsePreviousAppDir=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "startup"; Description: "Start FlowX automatically when I sign in to Windows"; GroupDescription: "Startup:"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\FlowX"; Filename: "{app}\FlowX.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\FlowX"; Filename: "{app}\FlowX.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "FlowX"; ValueData: """{app}\FlowX.exe"""; Flags: uninsdeletevalue; Tasks: startup

