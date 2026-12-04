; CI-only limited scope rehearsal. Never publish as a rights-cleared release.
[Setup]
AppId={{78A922D9-56C0-4435-97F2-00C680F1B31F}
AppName=Chronikologio Limited Rights Review
AppVersion=0.0.1
DefaultDirName={localappdata}\GS App Labs\Chronikologio Limited Rights Review
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
UsePreviousAppDir=no
OutputDir=..\source-staging\limited-installer
OutputBaseFilename=ChronikologioLimitedReviewSetup
Compression=lzma2
SolidCompression=yes
Uninstallable=yes
[Files]
Source: "..\source-staging\limited-review-app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
