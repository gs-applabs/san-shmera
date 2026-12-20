; Isolated preview: no replacement of the production app, protocol or plugin.
#define MyAppExe "Chronikologio.exe"
#ifndef HeritageVersion
  #error HeritageVersion must be supplied by tools/build-wpf-preview.ps1
#endif
#ifndef HeritageFileVersion
  #error HeritageFileVersion must be supplied by tools/build-wpf-preview.ps1
#endif
[Setup]
AppId={{61F68FA2-4CB8-4D47-91C0-84DB6DE4F117}
AppName=Chronikologio Heritage Preview
AppVersion={#HeritageVersion}
VersionInfoVersion={#HeritageFileVersion}
VersionInfoTextVersion={#HeritageFileVersion}
VersionInfoProductVersion={#HeritageFileVersion}
VersionInfoProductTextVersion={#HeritageVersion}
AppPublisher=GS App Labs
DefaultDirName={autopf64}\Chronikologio Heritage Preview
UsePreviousAppDir=no
DisableWelcomePage=no
DefaultGroupName=Chronikologio Heritage Preview
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\Output
OutputBaseFilename=ChronikologioHeritagePreviewSetup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern dynamic
WizardImageFile=wizard-product-light.png
WizardImageFileDynamicDark=wizard-product-dark.png
WizardSmallImageFile=assets\wizard-small.png
WizardSmallImageFileDynamicDark=assets\wizard-small.png
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\src\Chronikologio.Windows\chronikologio.ico
UninstallDisplayIcon={app}\{#MyAppExe}
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "greek"; MessagesFile: "Greek.isl"
[Files]
Source: "..\dist-wpf\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
[Icons]
Name: "{group}\Chronikologio Heritage Preview"; Filename: "{app}\{#MyAppExe}"; WorkingDir: "{app}"
[CustomMessages]
english.RepairTitle=Repair Chronikologio Heritage Preview
greek.RepairTitle=Επιδιόρθωση Χρονολογίου Heritage Preview
english.RepairDetails=Restore the installed version without changing personal calendar, settings or reminders.
greek.RepairDetails=Επαναφορά της εγκατεστημένης έκδοσης χωρίς αλλαγή προσωπικού ημερολογίου, ρυθμίσεων ή υπενθυμίσεων.
english.RepairUnavailable=Repair requires the same installed Heritage Preview version and location.
greek.RepairUnavailable=Απαιτείται ίδια εγκατεστημένη έκδοση Heritage Preview και ίδια διαδρομή.
english.LaunchHeritage=Launch Heritage Preview
greek.LaunchHeritage=Εκκίνηση Χρονολογίου Heritage
english.PlayIntro=Watch the OPSIS introduction (15 s)
greek.PlayIntro=Προβολή της εισαγωγής OPSIS (15 δευτ.)
[Run]
; Optional OPSIS introduction, as in Opsis: no nowait, so it ends (or is skipped, 22 s at most) before the program starts.
Filename: "{app}\{#MyAppExe}"; Parameters: "--installer-intro {language}"; Description: "{cm:PlayIntro}"; Flags: waituntilterminated postinstall skipifsilent runasoriginaluser; Check: IsNormalInstall
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchHeritage}"; Flags: nowait postinstall skipifsilent runasoriginaluser; Check: IsNormalInstall
; One-click update from the program (/RELAUNCH=1): it opens again when the setup ends, without the rights of the setup.
Filename: "{app}\{#MyAppExe}"; Check: WantsRelaunch; Flags: nowait runasoriginaluser

[UninstallRun]
Filename: "{app}\{#MyAppExe}"; Parameters: "--remove-installation-reminder-tasks"; Flags: runhidden waituntilterminated; RunOnceId: "HeritageReminderCleanup"

[Code]
const
  RepairKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{61F68FA2-4CB8-4D47-91C0-84DB6DE4F117}_is1';
var
  RepairMode: Boolean;
  RepairDir: String;

function ReadRepairTarget(var Dir: String): Boolean;
var
  Version: String;
begin
  Dir := '';
  Result := RegQueryStringValue(HKLM64, RepairKey, 'DisplayVersion', Version) and
    (Version = '{#HeritageVersion}') and
    RegQueryStringValue(HKLM64, RepairKey, 'InstallLocation', Dir) and (Dir <> '');
  if Result then Dir := RemoveBackslashUnlessRoot(Dir);
end;

function IsNormalInstall: Boolean;
begin
  Result := not RepairMode;
end;

procedure InitializeWizard();
begin
  if RepairMode then
  begin
    WizardForm.Caption := CustomMessage('RepairTitle');
    WizardForm.WelcomeLabel1.Caption := CustomMessage('RepairTitle');
    WizardForm.WelcomeLabel2.Caption := CustomMessage('RepairDetails');
    WizardForm.DirEdit.Text := RepairDir;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := RepairMode and ((PageID = wpSelectDir) or (PageID = wpSelectProgramGroup));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  CurrentDir: String;
begin
  Result := '';
  if RepairMode then
  begin
    if not ReadRepairTarget(CurrentDir) then Result := CustomMessage('RepairUnavailable')
    else if (CompareText(CurrentDir, RepairDir) <> 0) or
      (CompareText(RemoveBackslashUnlessRoot(WizardDirValue), RepairDir) <> 0) then
      Result := CustomMessage('RepairUnavailable');
  end;
end;

function WantsRelaunch: Boolean;
begin
  Result := not RepairMode and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function InitializeSetup: Boolean;
var
  FindRec: TFindRec;
  I: Integer;
  ExplicitRepair: Boolean;
  RequestedDir: String;
begin
  ExplicitRepair := ExpandConstant('{param:REPAIR|0}') = '1';
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/REPAIR') = 0 then ExplicitRepair := True;
  RepairMode := ReadRepairTarget(RepairDir);
  RequestedDir := ExpandConstant('{param:DIR|}');
  if ExplicitRepair and (not RepairMode or
    ((RequestedDir <> '') and (CompareText(RemoveBackslashUnlessRoot(RequestedDir), RepairDir) <> 0))) then
  begin
    Log('Repair refused: matching installed Heritage Preview version and location required.');
    SuppressibleMsgBox(CustomMessage('RepairUnavailable'), mbError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\11.*'), FindRec);
  if Result then FindClose(FindRec)
  else SuppressibleMsgBox('Απαιτείται .NET 11 Desktop Runtime x64. / .NET 11 Desktop Runtime x64 is required. https://dotnet.microsoft.com/download/dotnet/11.0', mbError, MB_OK, IDOK);
end;
