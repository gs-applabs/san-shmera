param([switch]$SkipInstaller,[switch]$InstallerOnly)
if ($SkipInstaller -and $InstallerOnly) { throw "Choose one build mode" }
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$dest = Join-Path $PWD 'dist-wpf/app'
if (!$InstallerOnly) {
if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
dotnet publish src/Chronikologio.Wpf -c Release -r win-x64 --self-contained false -o $dest
if ($LASTEXITCODE -ne 0) { throw 'WPF publish failed' }
Copy-Item data (Join-Path $dest 'data') -Recurse
python tools/pack_media.py (Join-Path $dest 'data') --remove-loose
if ($LASTEXITCODE -ne 0) { throw 'Data packing failed' }
Get-ChildItem $dest -Filter '*.pdb' -Recurse | Remove-Item
}
if ($SkipInstaller) { return }
if (!(Test-Path (Join-Path $dest 'Chronikologio.Wpf.Preview.exe'))) { throw 'Published WPF app missing' }
$iscc = @("$env:LOCALAPPDATA\Programs", $env:ProgramFiles, ${env:ProgramFiles(x86)}) | Where-Object { $_ -and (Test-Path $_) } |
    ForEach-Object { Get-ChildItem $_ -Directory -Filter 'Inno Setup*' -ErrorAction SilentlyContinue } | Sort-Object Name -Descending |
    ForEach-Object { Join-Path $_.FullName 'ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (!$iscc) { throw 'Inno Setup compiler not found' }
[xml]$project = Get-Content 'src/Chronikologio.Wpf/Chronikologio.Wpf.csproj' -Raw
$version = [string]$project.Project.PropertyGroup.Version
$fileVersion = [string]$project.Project.PropertyGroup.FileVersion
if ($version -notmatch '^\d+\.\d+\.\d+(-(alpha|beta|rc)\.[1-9]\d*)?
if ($LASTEXITCODE -ne 0) { throw 'Inno compilation failed' }
 $exe = 'Output/ChronikologioHeritagePreviewSetup.exe'
if ([Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path $exe).Path).FileVersion -ne $fileVersion) { throw 'Installer version does not match assembly' }
(Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() + ' *ChronikologioHeritagePreviewSetup.exe' | Set-Content "$exe.sha256" -Encoding ascii
 -or $fileVersion -notmatch '^\d+\.\d+\.\d+\.\d+
if ($LASTEXITCODE -ne 0) { throw 'Inno compilation failed' }
$exe = 'Output/ChronikologioHeritagePreviewSetup.exe'
(Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() + ' *ChronikologioHeritagePreviewSetup.exe' | Set-Content "$exe.sha256" -Encoding ascii
) { throw 'Invalid Heritage version properties' }
$publishedVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $dest 'Chronikologio.Wpf.Preview.dll'))
if ($publishedVersion.FileVersion -ne $fileVersion -or (($publishedVersion.ProductVersion -split '\+')[0] -ne $version)) { throw 'Published assembly does not match project version' }
& $iscc /Q "/DHeritageVersion=$version" "/DHeritageFileVersion=$fileVersion" installer/ChronikologioHeritagePreview.iss
if ($LASTEXITCODE -ne 0) { throw 'Inno compilation failed' }
$exe = 'Output/ChronikologioHeritagePreviewSetup.exe'
(Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() + ' *ChronikologioHeritagePreviewSetup.exe' | Set-Content "$exe.sha256" -Encoding ascii
