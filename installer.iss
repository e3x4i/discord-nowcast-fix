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
const
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  StartupName = 'discord-nowcast';
  StartupArgument = ' --windows-startup';

function InstalledCommand(): String;
begin
  Result := '"' + ExpandConstant('{app}\discord-nowcast.exe') + '"';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Command: String;
begin
  if CurStep <> ssPostInstall then
    Exit;
  if RegQueryStringValue(HKCU, StartupKey, StartupName, Command) then
    if CompareText(Command, InstalledCommand()) = 0 then
      RegWriteStringValue(HKCU, StartupKey, StartupName, InstalledCommand() + StartupArgument);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;
  if RegQueryStringValue(HKCU, StartupKey, StartupName, Command) then
    if (CompareText(Command, InstalledCommand()) = 0) or
       (CompareText(Command, InstalledCommand() + StartupArgument) = 0) then
      RegDeleteValue(HKCU, StartupKey, StartupName);
end;
