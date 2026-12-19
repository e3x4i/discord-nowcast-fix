#define AppVersion "2.0.1"
[Setup]
AppId={{8816365F-7C0D-4ABE-94EA-A35981E06CEF}
AppName=Discord Nowcast Fix
AppVersion={#AppVersion}
AppVerName=Discord Nowcast Fix {#AppVersion} [TEST]
AppPublisher=e3x4i
AppPublisherURL=https://github.com/e3x4i/discord-nowcast-fix
AppSupportURL=https://github.com/e3x4i/discord-nowcast-fix/issues
DefaultDirName={localappdata}\Programs\Discord Nowcast Fix
DefaultGroupName=Discord Nowcast Fix
PrivilegesRequired=lowest
OutputDir=dist/2.0.1
OutputBaseFilename=Discord-Nowcast-Fix-Setup-{#AppVersion}
SetupIconFile=src\app.ico
UninstallDisplayIcon={app}\Nowcast.Fix.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
LanguageDetectionMethod=none
UsePreviousLanguage=no
AppMutex=Local\nowcast-fix-native
CloseApplications=yes
RestartApplications=no
LicenseFile=LICENSE
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "build\Nowcast-en\*"; DestDir: "{app}"; Excludes: "language.txt,data\*"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Discord Nowcast Fix"; Filename: "{app}\Nowcast.Fix.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Discord Nowcast Fix"; Filename: "{app}\Nowcast.Fix.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\Nowcast.Fix.exe"; Description: "{cm:LaunchProgram,Discord Nowcast Fix}"; Flags: nowait postinstall skipifsilent
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "NowcastFixNative"; ValueData: """{app}\Nowcast.Fix.exe"" --tray"; Check: ExistingStartup; Flags: uninsdeletevalue
[Code]
function ExistingStartup: Boolean;
begin
  Result := RegValueExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'NowcastFixNative');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Code: String;
begin
  if CurStep = ssPostInstall then begin
    Code := 'en';
    if ActiveLanguage = 'russian' then Code := 'ru';
    if not SaveStringToFile(ExpandConstant('{app}\language.txt'), Code, False) then
      RaiseException('Could not save application language.');
  end;
end;
