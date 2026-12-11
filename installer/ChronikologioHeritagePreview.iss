; Isolated preview: no replacement of the production app, protocol or plugin.
#define MyAppExe "Chronikologio.Wpf.Preview.exe"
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
english.LaunchHeritage=Launch Heritage Preview
greek.LaunchHeritage=Εκκίνηση Χρονολογίου Heritage
english.PlayIntro=Watch the OPSIS introduction (15 s)
greek.PlayIntro=Προβολή της εισαγωγής OPSIS (15 δευτ.)
[Run]
; Optional OPSIS introduction, as in Opsis: no nowait, so it ends (or is skipped, 22 s at most) before the program starts.
Filename: "{app}\{#MyAppExe}"; Parameters: "--installer-intro {language}"; Description: "{cm:PlayIntro}"; Flags: waituntilterminated postinstall skipifsilent runasoriginaluser
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchHeritage}"; Flags: nowait postinstall skipifsilent runasoriginaluser
; One-click update from the program (/RELAUNCH=1): it opens again when the setup ends, without the rights of the setup.
Filename: "{app}\{#MyAppExe}"; Check: WantsRelaunch; Flags: nowait runasoriginaluser

[UninstallRun]
Filename: "{app}\{#MyAppExe}"; Parameters: "--remove-installation-reminder-tasks"; Flags: runhidden waituntilterminated; RunOnceId: "HeritageReminderCleanup"

[Code]
function WantsRelaunch: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;

function InitializeSetup: Boolean;
var
  FindRec: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\11.*'), FindRec);
  if Result then FindClose(FindRec)
  else SuppressibleMsgBox('Απαιτείται .NET 11 Desktop Runtime x64. / .NET 11 Desktop Runtime x64 is required. https://dotnet.microsoft.com/download/dotnet/11.0', mbError, MB_OK, IDOK);
end;
