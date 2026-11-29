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
& $iscc /Q installer/ChronikologioHeritagePreview.iss
if ($LASTEXITCODE -ne 0) { throw 'Inno compilation failed' }
$exe = 'Output/ChronikologioHeritagePreviewSetup.exe'
(Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() + ' *ChronikologioHeritagePreviewSetup.exe' | Set-Content "$exe.sha256" -Encoding ascii
