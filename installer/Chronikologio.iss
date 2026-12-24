; Inno Setup script for Chronikologio (also compiles with 7.x). Build with build-installer.bat, which publishes into dist\ first.
;
; Components:
;   app     the stand-alone Chronikologio window (Start menu entry, optional desktop icon)
;   plugin  the Opsis plugin. The setup finds Opsis (its uninstall entry), checks that its plugin contract has the feeds and widgets
;           (OpsisNewsCrawler.Plugin.Abstractions.dll contains "PluginFeeds"), closes Opsis, copies the plugin to <Opsis folder>\plugins\Chronikologio
;           when Opsis is under Program Files (a protected folder: loaded without the SHA-256 approval) or to %AppData%\Opsis\plugins\Chronikologio
;           for a per-user Opsis (Opsis then asks for the approval), and starts Opsis again. Without a suitable Opsis the plugin is not installed and
;           the setup says so. The uninstaller removes only the plugin files and its approval entry, never Opsis. install-plugin.bat is for developers.
; Silent install:  ChronikologioSetup.exe /VERYSILENT /COMPONENTS="app,plugin"
#define MyAppName "Χρονικολόγιο"
#define MyAppVersion "2.0.0"
#define MyAppExe "Chronikologio.exe"
#ifndef DistDir
  #define DistDir "..\dist"
#endif

[Setup]
AppId={{B7C4E2A1-5D3F-4E8A-9C61-2F0A8D7E4B93}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
VersionInfoVersion=2.0.0.5
AppPublisher=Chronikologio
DefaultDirName={autopf64}\Chronikologio
DefaultGroupName={#MyAppName}
OutputDir=..\Output
OutputBaseFilename=ChronikologioSetup
Compression=lzma2/ultra64
LZMADictionarySize=262144
LZMAUseSeparateProcess=yes
LZMANumBlockThreads=2
SolidCompression=yes
; The application goes to C:\Program Files\Chronikologio, which needs administrator rights (with "lowest" {autopf} would be a folder under AppData).
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExe}
SetupIconFile=..\src\Chronikologio.Windows\chronikologio.ico
; the pictures of the pages (made from the icon by tools\installer\Make-WizardImages.ps1)
WizardStyle=modern dynamic
WizardImageFile=wizard-product-light.png
WizardImageFileDynamicDark=wizard-product-dark.png
WizardSmallImageFile=assets\wizard-small.png
WizardSmallImageFileDynamicDark=assets\wizard-small.png
; The running programs that hold the files are closed by the [Code] section below (Opsis loads the plugins into its own process), without a question.
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=auto
LanguageDetectionMethod=uilanguage

[Languages]
Name: "greek"; MessagesFile: "Greek.isl"; LicenseFile: "license-el.txt"; InfoBeforeFile: "about-el.txt"
Name: "english"; MessagesFile: "compiler:Default.isl"; LicenseFile: "license-en.txt"; InfoBeforeFile: "about-en.txt"

[CustomMessages]
english.RepairTitle=Repair Chronikologio
greek.RepairTitle=Επιδιόρθωση Χρονικολογίου
english.RepairDetails=Restores the program files of the installed version. Your personal calendar, settings, reminders, plugin approval and shortcuts choices are kept. Nothing else is downloaded or started.
greek.RepairDetails=Επαναφέρει τα αρχεία προγράμματος της εγκατεστημένης έκδοσης. Το προσωπικό ημερολόγιο, οι ρυθμίσεις, οι υπενθυμίσεις, η έγκριση του plugin και οι επιλογές συντομεύσεων διατηρούνται. Δεν γίνεται λήψη ούτε εκκίνηση άλλου προγράμματος.
english.RepairUnavailable=Repair needs the same installed version of Chronikologio in its original folder. Use the installer of the installed version.
greek.RepairUnavailable=Η επιδιόρθωση απαιτεί την ίδια εγκατεστημένη έκδοση του Χρονικολογίου στον αρχικό της φάκελο. Χρησιμοποίησε το πρόγραμμα εγκατάστασης της εγκατεστημένης έκδοσης.

[Types]
Name: "full"; Description: "Πλήρης εγκατάσταση"
Name: "custom"; Description: "Προσαρμοσμένη εγκατάσταση"; Flags: iscustom

[Components]
Name: "app"; Description: "Εφαρμογή Χρονικολόγιο"; Types: full custom; Flags: fixed
Name: "plugin"; Description: "Plugin για το Opsis (ημερολόγιο widget και ροή «Σαν σήμερα»). Απαιτεί Opsis 2.4.3 ή νεότερο· το Opsis κλείνει και ξανανοίγει."; Types: full

[Tasks]
Name: "desktopicon"; Description: "Δημιουργία συντόμευσης στην επιφάνεια εργασίας"; Components: app; Flags: unchecked
Name: "historylinks"; Description: "chronikologio:// — ιστορικοί σύνδεσμοι / historical links"; Components: app; Flags: unchecked

[InstallDelete]
; files of the 1.x window that the 2.0 program does not use
Type: files; Name: "{app}\Chronikologio.UI.dll"

[Files]
Source: "{#DistDir}\legacy-cleanup.txt"; Flags: dontcopy
Source: "{#DistDir}\app\*"; DestDir: "{app}"; Components: app; Flags: recursesubdirs ignoreversion
Source: "license-el.txt"; DestDir: "{app}"; DestName: "LICENSE-el.txt"; Components: app; Flags: ignoreversion
Source: "license-en.txt"; DestDir: "{app}"; DestName: "LICENSE-en.txt"; Components: app; Flags: ignoreversion
; The plugin goes into the plugins folder of the Opsis that was found (see [Code]).
Source: "{#DistDir}\plugin\*"; Excludes: "\data\*"; DestDir: "{code:PluginDir}"; Components: plugin; Flags: recursesubdirs ignoreversion; Check: PluginWillInstall
Source: "shared-library.txt"; DestDir: "{app}"; DestName: "library-format.txt"; Components: app; Flags: ignoreversion
Source: "shared-library.txt"; DestDir: "{code:PluginDir}"; Components: plugin; Flags: ignoreversion; Check: PluginWillInstall

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Components: app
Name: "{group}\Απεγκατάσταση"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon; Components: app

[Run]
Filename: "{app}\{#MyAppExe}"; Parameters: "--installer-intro {language}"; Description: "Προβολή της εισαγωγής OPSIS (15 δευτ.) / Watch the OPSIS introduction (15 s)"; Flags: waituntilterminated postinstall skipifsilent runasoriginaluser; Components: app; Check: IsNormalInstall
Filename: "{app}\{#MyAppExe}"; Description: "Εκκίνηση του Χρονικολόγιου"; Flags: nowait postinstall skipifsilent runasoriginaluser; Components: app; Check: IsNormalInstall
; One-click update from the program (/RELAUNCH=1): it opens again when the setup ends, without the rights of the setup.
Filename: "{app}\{#MyAppExe}"; Check: WantsRelaunch; Flags: nowait runasoriginaluser; Components: app
Filename: "{code:OpsisPath}"; Description: "Επανεκκίνηση του Opsis"; Flags: nowait runasoriginaluser; Check: OpsisWasClosed

[UninstallRun]
Filename: "{app}\{#MyAppExe}"; Parameters: "--remove-installation-reminder-tasks"; Flags: runhidden waituntilterminated; RunOnceId: "ReminderCleanup"

[Code]
const
  HistoryProtocolKey = 'SOFTWARE\Classes\chronikologio';
  HistoryProtocolOwner = 'GS App Labs / Chronikologio';
  OpsisKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{A9E8F765-1234-4567-89AB-CDEF01234567}_is1';

  RepairKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{B7C4E2A1-5D3F-4E8A-9C61-2F0A8D7E4B93}_is1';

var
  RepairMode: Boolean;       { the same version is already installed: restore its files, keep every choice }
  RepairDir: String;
  OpsisClosed: Boolean;
  OpsisDir: String;          { folder of the installed Opsis, '' when it is not installed }
  OpsisProtected: Boolean;   { under Program Files: its plugins folder needs no approval }
  OpsisContractOk: Boolean;  { its plugin contract has the widgets and feeds }

function ReadRepairTarget(var Dir: String): Boolean;
var
  Version: String;
begin
  Dir := '';
  Result := RegQueryStringValue(HKLM64, RepairKey, 'DisplayVersion', Version) and
    (Version = '{#MyAppVersion}') and
    RegQueryStringValue(HKLM64, RepairKey, 'InstallLocation', Dir) and (Dir <> '');
  if Result then Dir := RemoveBackslashUnlessRoot(Dir);
end;

function IsNormalInstall: Boolean;
begin
  Result := not RepairMode;
end;

{ /REPAIR or /REPAIR=1 asks for a repair only: refuse instead of installing, upgrading or downgrading. }
function RepairRequestRefused: Boolean;
var
  I: Integer;
  Explicit: Boolean;
  Requested: String;
begin
  Explicit := ExpandConstant('{param:REPAIR|0}') = '1';
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/REPAIR') = 0 then Explicit := True;
  RepairMode := ReadRepairTarget(RepairDir);
  Requested := ExpandConstant('{param:DIR|}');
  Result := Explicit and (not RepairMode or
    ((Requested <> '') and (CompareText(RemoveBackslashUnlessRoot(Requested), RepairDir) <> 0)));
end;

procedure InitializeWizard;
begin
  if not RepairMode then Exit;
  WizardForm.Caption := CustomMessage('RepairTitle');
  WizardForm.WelcomeLabel1.Caption := CustomMessage('RepairTitle');
  WizardForm.WelcomeLabel2.Caption := CustomMessage('RepairDetails');
  WizardForm.DirEdit.Text := RepairDir;
end;

{ A repair keeps the folder, components and tasks of the installation (UsePrevious* defaults). }
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := RepairMode and ((PageID = wpLicense) or (PageID = wpInfoBefore) or (PageID = wpSelectDir) or
    (PageID = wpSelectProgramGroup) or (PageID = wpSelectComponents) or (PageID = wpSelectTasks));
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo + NewLine + NewLine + MemoComponentsInfo;
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
  if RepairMode then Result := CustomMessage('RepairTitle') + NewLine + CustomMessage('RepairDetails') + NewLine + NewLine + Result;
end;

function IsRunning(const Image: String): Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\cmd.exe'), '/C tasklist /FI "IMAGENAME eq ' + Image + '" | find /I "' + Image + '" >nul', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

{ Asks the program to close, waits a few seconds, and ends it if it is still there. }
function CloseProgram(const Image: String): Boolean;
var
  Code, I: Integer;
begin
  Result := True;
  if not IsRunning(Image) then Exit;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM "' + Image + '"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  for I := 1 to 16 do
  begin
    if not IsRunning(Image) then Exit;
    Sleep(500);
  end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM "' + Image + '"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(800);
  Result := not IsRunning(Image);
end;

function ReadOpsisDir: String;
var
  Dir: String;
begin
  Result := '';
  if not RegQueryStringValue(HKLM64, OpsisKey, 'InstallLocation', Dir) then
    if not RegQueryStringValue(HKLM32, OpsisKey, 'InstallLocation', Dir) then
      if not RegQueryStringValue(HKCU64, OpsisKey, 'InstallLocation', Dir) then
        Dir := '';
  Dir := RemoveBackslash(Dir);
  if (Dir <> '') and FileExists(Dir + '\Opsis.exe') then Result := Dir;
end;

function IsUnder(const Dir, Parent: String): Boolean;
begin
  Result := (Dir <> '') and (Parent <> '') and (Pos(Lowercase(AddBackslash(Parent)), Lowercase(AddBackslash(Dir))) = 1);
end;

{ The contract file of Opsis must contain the type PluginFeeds (an older Opsis cannot load a plugin that offers widgets and feeds). }
function ContractHasFeeds(const Dir: String): Boolean;
var
  S: AnsiString;
begin
  Result := LoadStringFromFile(Dir + '\OpsisNewsCrawler.Plugin.Abstractions.dll', S) and (Pos('PluginFeeds', String(S)) > 0);
end;

function OpsisPath(Param: String): String;
begin
  Result := OpsisDir + '\Opsis.exe';
end;

function PluginWillInstall: Boolean;
begin
  Result := (OpsisDir <> '') and OpsisContractOk;
end;

{ <Opsis folder>\plugins\Chronikologio for an Opsis under Program Files, %AppData%\Opsis\plugins\Chronikologio otherwise. }
function PluginDir(Param: String): String;
begin
  if OpsisProtected and (OpsisDir <> '') then Result := OpsisDir + '\plugins\Chronikologio'
  else Result := ExpandConstant('{userappdata}\Opsis\plugins\Chronikologio');
end;

function OpsisWasClosed: Boolean;
begin
  Result := OpsisClosed and (OpsisDir <> '') and FileExists(OpsisPath(''));
end;

procedure FindOpsis;
begin
  OpsisDir := ReadOpsisDir;
  OpsisProtected := IsUnder(OpsisDir, ExpandConstant('{commonpf64}')) or IsUnder(OpsisDir, ExpandConstant('{commonpf32}'));
  OpsisContractOk := (OpsisDir <> '') and ContractHasFeeds(OpsisDir);
  Log('Opsis folder: "' + OpsisDir + '", protected: ' + IntToStr(Ord(OpsisProtected)) + ', contract with feeds: ' + IntToStr(Ord(OpsisContractOk)));
end;

{ The program is framework-dependent: it needs the .NET 11 Desktop Runtime (x64). }
function DotNetDesktop11Present: Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\11.*'), FindRec) then
  begin
    Result := True;
    FindClose(FindRec);
  end;
end;

function WantsRelaunch: Boolean;
begin
  Result := not RepairMode and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function InitializeSetup: Boolean;
var
  Code: Integer;
begin
  Result := True;
  if RepairRequestRefused then
  begin
    Log('Repair refused: the same installed version in its original folder is required.');
    SuppressibleMsgBox(CustomMessage('RepairUnavailable'), mbError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;
  if not DotNetDesktop11Present then
    if SuppressibleMsgBox('Το Χρονικολόγιο απαιτεί το .NET 11 Desktop Runtime (x64), που δεν βρέθηκε. Να ανοίξει η σελίδα λήψης; Η εγκατάσταση συνεχίζεται, αλλά το πρόγραμμα δεν θα ξεκινήσει χωρίς αυτό.' + #13#10 +
      'Chronikologio needs the .NET 11 Desktop Runtime (x64), which was not found. Open the download page? Setup continues, but the program will not start without it.', mbConfirmation, MB_YESNO, IDNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/11.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
  FindOpsis;
end;

{ Removes the entry of the plugin from the approvals of Opsis (the SHA-256 of an old build means nothing for the next one). }
procedure ForgetApproval;
var
  Code: Integer;
  Cmd: String;
begin
  Cmd := '-NoProfile -ExecutionPolicy Bypass -Command "$f = Join-Path $env:APPDATA ''Opsis\plugin-trust.json''; if (Test-Path $f) { ' +
    '$all = @(Get-Content $f -Raw | ConvertFrom-Json); $keep = @($all | Where-Object { $_.Name -ne ''Chronikologio'' }); ' +
    'if ($keep.Count -ne $all.Count) { $json = if ($keep.Count -eq 0) { ''[]'' } else { ConvertTo-Json -InputObject $keep }; ' +
    '[IO.File]::WriteAllText($f, $json, (New-Object Text.UTF8Encoding($false))) } }"';
  Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Cmd, '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

{ Opsis loads the plugins into its own process, so its plugin files (and the ones of the other plugins) are locked while it runs. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if RepairMode then
  begin
    if not ReadRepairTarget(RepairDir) or (CompareText(RemoveBackslashUnlessRoot(WizardDirValue), RepairDir) <> 0) then
    begin
      Result := CustomMessage('RepairUnavailable');
      Exit;
    end;
  end;
  if not CloseProgram('Chronikologio.exe') then
    Result := 'Το Χρονικολόγιο δεν κλείνει. Κλείσε το και ξαναδοκίμασε.';
  if WizardIsComponentSelected('plugin') then
  begin
    if OpsisDir = '' then
      SuppressibleMsgBox('Δεν βρέθηκε εγκατεστημένο το Opsis, οπότε το plugin δεν θα εγκατασταθεί. Εγκατέστησε πρώτα το Opsis και τρέξε ξανά αυτό το πρόγραμμα εγκατάστασης.' + #13#10 + 'Opsis was not found, so the plugin is not installed.', mbInformation, MB_OK, IDOK)
    else if not OpsisContractOk then
      SuppressibleMsgBox('Το Opsis που βρέθηκε (' + OpsisDir + ') έχει παλαιότερο συμβόλαιο plugin και δεν μπορεί να φορτώσει το plugin του Χρονικολόγιου, οπότε δεν θα εγκατασταθεί. Αναβάθμισε το Opsis σε έκδοση 2.4.3 ή νεότερη και τρέξε ξανά την εγκατάσταση.' + #13#10 + 'This Opsis has an older plugin contract; the plugin is not installed.', mbInformation, MB_OK, IDOK)
    else if not OpsisProtected then
      SuppressibleMsgBox('Το Opsis είναι εγκατεστημένο σε φάκελο χρήστη: το plugin μπαίνει στο %AppData%\Opsis\plugins και το Opsis θα ζητήσει την έγκρισή σου όταν ξεκινήσει.', mbInformation, MB_OK, IDOK);
  end;
  if (Result = '') and WizardIsComponentSelected('plugin') and PluginWillInstall then
  begin
    OpsisClosed := IsRunning('Opsis.exe');
    if not CloseProgram('Opsis.exe') then
      Result := 'Το Opsis δεν κλείνει. Κλείσε το (και τα plugins του) και ξαναδοκίμασε.';
  end;
end;

{ Only exact vendor copies in protected folders may be removed. Never follow
  reparse points, delete unknown files or recursively delete a data directory. }
function ChronFileAttributes(Name: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function NoReparseAncestors(const FileName: String): Boolean;
var
  Current, Parent: String;
  Attr: LongWord;
begin
  Result := False;
  Current := FileName;
  while Current <> '' do
  begin
    Attr := ChronFileAttributes(Current);
    if (Attr = $FFFFFFFF) or ((Attr and $400) <> 0) then Exit;
    Parent := ExtractFileDir(Current);
    if Parent = Current then Break;
    Current := Parent;
  end;
  Result := True;
end;

procedure CleanMatchingLegacyData(const Root: String);
var
  Lines: TArrayOfString;
  I, SplitAt, Removed: Integer;
  Rel, Hash, Target: String;
begin
  if not (IsUnder(Root, ExpandConstant('{commonpf64}')) or IsUnder(Root, ExpandConstant('{commonpf32}'))) then
  begin
    Log('Legacy cleanup skipped outside protected program directories.');
    Exit;
  end;
  if not DirExists(Root) then Exit;
  if not LoadStringsFromFile(ExpandConstant('{tmp}\legacy-cleanup.txt'), Lines) then Exit;
  Removed := 0;
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    SplitAt := Pos('|', Lines[I]);
    if SplitAt <= 1 then Continue;
    Rel := Copy(Lines[I], 1, SplitAt - 1);
    Hash := Copy(Lines[I], SplitAt + 1, Length(Lines[I]));
    StringChangeEx(Rel, '/', '\', True);
    if (Length(Hash) <> 64) or (Pos('..', Rel) > 0) or (Pos(':', Rel) > 0) or
       (Copy(Rel, 1, 1) = '\') then Continue;
    Target := AddBackslash(Root) + Rel;
    if not FileExists(Target) then Continue;
    if not NoReparseAncestors(Target) then Continue;
    try
      if CompareText(GetSHA256OfFile(Target), Hash) = 0 then
        if DeleteFile(Target) then Removed := Removed + 1;
    except
      Log('Legacy file retained: ' + Target);
    end;
  end;
  Log('Exact legacy files removed: ' + IntToStr(Removed));
end;

{ Optional machine-wide URI association. Never replace a foreign association;
  remove only the values still owned by this exact installation. }
function HistoryProtocolCommand: String;
begin
  Result := '"' + ExpandConstant('{app}\{#MyAppExe}') + '" --entry "%1"';
end;

function OwnHistoryProtocol: Boolean;
var
  Owner, Command: String;
begin
  Result := RegQueryStringValue(HKLM64, HistoryProtocolKey, 'ChronikologioOwner', Owner) and
    (Owner = HistoryProtocolOwner) and
    RegQueryStringValue(HKLM64, HistoryProtocolKey + '\shell\open\command', '', Command) and
    (Command = HistoryProtocolCommand);
end;

procedure RemoveHistoryProtocol;
var
  Value: String;
begin
  if not OwnHistoryProtocol then Exit;
  RegDeleteValue(HKLM64, HistoryProtocolKey + '\shell\open\command', '');
  RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey + '\shell\open\command');
  RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey + '\shell\open');
  RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey + '\shell');
  if RegQueryStringValue(HKLM64, HistoryProtocolKey, '', Value) and
     (Value = 'URL:Chronikologio historical entry') then
    RegDeleteValue(HKLM64, HistoryProtocolKey, '');
  if RegQueryStringValue(HKLM64, HistoryProtocolKey, 'URL Protocol', Value) and (Value = '') then
    RegDeleteValue(HKLM64, HistoryProtocolKey, 'URL Protocol');
  RegDeleteValue(HKLM64, HistoryProtocolKey, 'ChronikologioOwner');
  RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey);
end;

procedure InstallHistoryProtocol;
begin
  if not WizardIsTaskSelected('historylinks') then
  begin
    RemoveHistoryProtocol;
    Exit;
  end;
  if OwnHistoryProtocol then Exit;
  if RegKeyExists(HKLM64, HistoryProtocolKey) or RegKeyExists(HKCU64, HistoryProtocolKey) then
  begin
    Log('Existing chronikologio protocol association retained.');
    Exit;
  end;
  if not FileExists(ExpandConstant('{app}\{#MyAppExe}')) then Exit;
  if not RegWriteStringValue(HKLM64, HistoryProtocolKey + '\shell\open\command', '', HistoryProtocolCommand) then
  begin
    Log('Unable to register historical link command.');
    Exit;
  end;
  if not RegWriteStringValue(HKLM64, HistoryProtocolKey, 'ChronikologioOwner', HistoryProtocolOwner) then
  begin
    RegDeleteValue(HKLM64, HistoryProtocolKey + '\shell\open\command', '');
    RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey + '\shell\open\command');
    RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey + '\shell\open');
    RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey + '\shell');
    RegDeleteKeyIfEmpty(HKLM64, HistoryProtocolKey);
    Exit;
  end;
  if not RegWriteStringValue(HKLM64, HistoryProtocolKey, '', 'URL:Chronikologio historical entry') or
     not RegWriteStringValue(HKLM64, HistoryProtocolKey, 'URL Protocol', '') then
    RemoveHistoryProtocol
  else Log('Registered optional historical entry protocol.');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardIsComponentSelected('app') then InstallHistoryProtocol;
  if (CurStep = ssInstall) and not RepairMode and WizardIsComponentSelected('plugin') and PluginWillInstall then
  begin
    ForgetApproval;
    { the user-level folder of the same plugin would load it twice }
    if OpsisProtected then DelTree(ExpandConstant('{userappdata}\Opsis\plugins\Chronikologio'), True, True, True);
  end;
  if (CurStep = ssPostInstall) and not RepairMode and
     FileExists(ExpandConstant('{app}\data\texts.pack')) and
     FileExists(ExpandConstant('{app}\data\media.pack')) and
     FileExists(ExpandConstant('{app}\data\media.index')) then
  begin
    ExtractTemporaryFile('legacy-cleanup.txt');
    CleanMatchingLegacyData(ExpandConstant('{app}\data'));
    if WizardIsComponentSelected('plugin') and PluginWillInstall and OpsisProtected then
      CleanMatchingLegacyData(PluginDir('') + '\data');
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  OpsisDir := ReadOpsisDir;
end;

{ The plugin files of Opsis are locked while it runs: close it, remove only the plugin (its files, its folder and its approval), start Opsis again. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    RemoveHistoryProtocol;
    OpsisClosed := IsRunning('Opsis.exe');
    if OpsisClosed then CloseProgram('Opsis.exe');
  end
  else if CurUninstallStep = usPostUninstall then
  begin
    if OpsisDir <> '' then DelTree(OpsisDir + '\plugins\Chronikologio', True, True, True);
    DelTree(ExpandConstant('{userappdata}\Opsis\plugins\Chronikologio'), True, True, True);
    ForgetApproval;
    if OpsisClosed and (OpsisDir <> '') and FileExists(OpsisDir + '\Opsis.exe') then
      ExecAsOriginalUser(OpsisDir + '\Opsis.exe', '', OpsisDir, SW_SHOWNORMAL, ewNoWait, Code);
  end;
end;
