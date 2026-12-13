; Compile with:
;   ISCC.exe /DPreparedRoot=<absolute-prepared-root> /DAppVersion=<version> /DInstallerOutput=<absolute-output-directory> Malco.iss

#ifndef PreparedRoot
  #error PreparedRoot must name the complete prepared Malco install root.
#endif

#ifndef AppVersion
  #error AppVersion must identify the prepared Malco release.
#endif

#ifndef InstallerOutput
  #define InstallerOutput "."
#endif

#define AppName "Malco"
#define LauncherName "Malco.Launcher.exe"

[Languages]
Name: "ko_kr"; MessagesFile: "compiler:Default.isl,compiler:Languages\Korean.isl,language-ko-KR.isl"
Name: "en_us"; MessagesFile: "compiler:Default.isl,language-en-US.isl"

[CustomMessages]
en_us.StartMalco=Start Malco
en_us.LanguageFailure=Could not save the selected Malco language.
ko_kr.StartMalco=Malco 시작
ko_kr.LanguageFailure=선택한 Malco 언어를 저장하지 못했습니다.

[Setup]
; Malco.Launcher UninstallEntry.cs writes DisplayVersion under this AppId.
AppId={{76D40A9B-231C-4FA4-9274-607E7A9A76E4}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoProductTextVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Malco
SetupIconFile=malco.ico
ShowLanguageDialog=yes
UsePreviousLanguage=no
LanguageDetectionMethod=none
DefaultDirName={localappdata}\Programs\Malco
DefaultGroupName=Malco
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
AppMutex=Local\Malco.Desktop.SingleInstance.v1,Local\Malco.Desktop.UpdateLauncher.v1
CloseApplications=no
RestartApplications=no
Uninstallable=yes
CreateUninstallRegKey=yes
UninstallDisplayIcon={app}\{#LauncherName}
OutputDir={#InstallerOutput}
OutputBaseFilename=Malco-{#AppVersion}-Setup
Compression=lzma2
SolidCompression=yes
DiskSpanning=no
WizardStyle=modern
SetupLogging=yes

[Files]
Source: "{#PreparedRoot}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Dirs]
Name: "{app}\data"

[Icons]
Name: "{userprograms}\Malco\Malco"; Filename: "{app}\{#LauncherName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#LauncherName}"

[Run]
Filename: "{app}\{#LauncherName}"; Description: "{cm:StartMalco}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\data\hud-layout.json"
Type: files; Name: "{app}\data\hud-layout.json.broken"
Type: files; Name: "{app}\data\hud-layout.json.install.tmp"
Type: files; Name: "{app}\data\hud-layout.json.saving.*.tmp"
Type: files; Name: "{app}\data\overlay-hud-metrics.json"
Type: files; Name: "{app}\data\telemetry-queue.json"
Type: files; Name: "{app}\data\telemetry-queue.json.*.tmp"
Type: files; Name: "{app}\data\game-start-telemetry-queue.json"
Type: files; Name: "{app}\data\game-start-telemetry-queue.json.*.tmp"
Type: files; Name: "{app}\data\telemetry-installation-id.txt"
Type: files; Name: "{app}\data\telemetry-installation-id.txt.*.tmp"
Type: files; Name: "{app}\data\icons.bin"
Type: files; Name: "{app}\data\icons.bin.tmp"
Type: files; Name: "{app}\data\installer-language.txt"
Type: dirifempty; Name: "{app}\data"
Type: filesandordirs; Name: "{app}\state"
Type: filesandordirs; Name: "{app}\cache"
Type: filesandordirs; Name: "{app}\logs"
Type: filesandordirs; Name: "{app}\versions"
Type: files; Name: "{app}\Malco.Launcher.exe.old"
Type: files; Name: "{app}\Malco.Launcher.exe.new"
Type: files; Name: "{app}\.malco-install-root"
Type: dirifempty; Name: "{app}"

[Code]
// A game keeps the bwrapi.dll it loaded until it exits. Windows lets a loaded file be renamed but not replaced,
// so a held file moves to the versions folder, where the launcher deletes it once it is free.
procedure SetAsideHeldFiles(const Directory, Destination: String);
var
  Entry: TFindRec;
  Path: String;
  Target: String;
  Index: Integer;
begin
  if not FindFirst(Directory + '\*', Entry) then
    Exit;
  try
    repeat
      Path := Directory + '\' + Entry.Name;
      if (Entry.Name = '.') or (Entry.Name = '..') then
      else if Entry.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
        SetAsideHeldFiles(Path, Destination)
      else if not DeleteFile(Path) then
      begin
        Index := 0;
        repeat
          Index := Index + 1;
          Target := Destination + '\' + Entry.Name + '.' + IntToStr(Index) + '.old';
        until not FileExists(Target);
        RenameFile(Path, Target);
      end;
    until not FindNext(Entry);
  finally
    FindClose(Entry);
  end;
end;

procedure SaveInstallerLanguage();
var
  LayoutPath: String;
  Language: String;
begin
  LayoutPath := ExpandConstant('{app}\data\hud-layout.json');
  if FileExists(LayoutPath) then
    Exit;
  if CompareText(ActiveLanguage, 'ko_kr') = 0 then
    Language := 'ko_KR'
  else
    Language := 'en_US';
  if not SaveStringToFile(LayoutPath,
      '{"Language": "' + Language + '"}', False) then
    RaiseException(ExpandConstant('{cm:LanguageFailure}'));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    SetAsideHeldFiles(ExpandConstant('{app}\versions\{#AppVersion}'), ExpandConstant('{app}\versions'))
  else if CurStep = ssPostInstall then
    SaveInstallerLanguage();
end;
