; CI-only limited scope rehearsal. Never publish as a rights-cleared release.
[Setup]
AppId={{F1A08361-9D31-44E3-A0C3-32CB9D98A721}
AppName=Chronikologio Historical Internal Review
AppVersion=0.0.1
DefaultDirName={localappdata}\GS App Labs\Chronikologio Historical Internal Review
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
UsePreviousAppDir=no
OutputDir=..\source-staging\historical-review-installer
OutputBaseFilename=ChronikologioHistoricalReviewSetup
Compression=lzma2
SolidCompression=yes
Uninstallable=yes
[Files]
Source: "..\source-staging\historical-review-app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
