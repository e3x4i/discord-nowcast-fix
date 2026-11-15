#ifndef AppVersion
  #error AppVersion must be set by build-installer.ps1
#endif

[Setup]
AppId={{8816365F-7C0D-4ABE-94EA-A35981E06CEF}
AppName=Discord Nowcast Fix
AppVersion={#AppVersion}
AppPublisher=e3x4i
AppMutex=Local\discord-nowcast
DefaultDirName={localappdata}\Programs\Discord Nowcast Fix
DefaultGroupName=Discord Nowcast Fix
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename=discord-nowcast-setup
SetupIconFile=assets\icon.ico
UninstallDisplayIcon={app}\discord-nowcast.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Files]
Source: "discord-nowcast.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[Icons]
Name: "{autoprograms}\Discord Nowcast Fix"; Filename: "{app}\discord-nowcast.exe"
Name: "{autodesktop}\Discord Nowcast Fix"; Filename: "{app}\discord-nowcast.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\discord-nowcast.exe"; Description: "Launch Discord Nowcast Fix"; Flags: postinstall nowait skipifsilent unchecked

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  StartupCommand: String;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;

  if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run',
    'discord-nowcast', StartupCommand) then
    if CompareText(StartupCommand, '"' + ExpandConstant('{app}\discord-nowcast.exe') + '"') = 0 then
      RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'discord-nowcast');
end;
