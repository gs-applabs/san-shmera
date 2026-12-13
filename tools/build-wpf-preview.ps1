param([switch]$SkipInstaller,[switch]$InstallerOnly)
if ($SkipInstaller -and $InstallerOnly) { throw 'Choose one build mode' }
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$dest = Join-Path $PWD 'dist-wpf/app'
if (!$InstallerOnly) {
    if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
    dotnet publish src/Chronikologio.Wpf -c Release -r win-x64 --self-contained false -o $dest
    if ($LASTEXITCODE -ne 0) { throw 'WPF publish failed' }
    # Atlas and museum: the validated snapshots (hashes and attribution in their manifests), beside the data folder.
    Copy-Item cultural-data (Join-Path $dest 'cultural-data') -Recurse
    $evidence = Join-Path $dest 'source-evidence/giga2-46571820545'
    New-Item -ItemType Directory -Force $evidence | Out-Null
    Copy-Item source-evidence/giga2-46571820545/met.json, source-evidence/giga2-46571820545/manifest.json $evidence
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
$versionNodes = @($project.SelectNodes('/Project/PropertyGroup/Version'))
$fileVersionNodes = @($project.SelectNodes('/Project/PropertyGroup/FileVersion'))
if ($versionNodes.Count -ne 1 -or $fileVersionNodes.Count -ne 1) { throw 'Expected exactly one Heritage version and file version' }
$version = $versionNodes[0].InnerText
$fileVersion = $fileVersionNodes[0].InnerText
if ($version -notmatch '^\d+\.\d+\.\d+(-(alpha|beta|rc)\.[1-9]\d*)?$' -or $fileVersion -notmatch '^\d+\.\d+\.\d+\.\d+$') { throw 'Invalid Heritage version properties' }
$publishedVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $dest 'Chronikologio.Wpf.Preview.dll'))
if ($publishedVersion.FileVersion -ne $fileVersion -or (($publishedVersion.ProductVersion -split '\+')[0] -ne $version)) { throw 'Published assembly does not match project version' }
$exe = 'Output/ChronikologioHeritagePreviewSetup.exe'
if (Test-Path $exe) { Remove-Item -LiteralPath $exe -Force }
if (Test-Path "$exe.sha256") { Remove-Item -LiteralPath "$exe.sha256" -Force }
& $iscc /Q "/DHeritageVersion=$version" "/DHeritageFileVersion=$fileVersion" installer/ChronikologioHeritagePreview.iss
if ($LASTEXITCODE -ne 0) { throw 'Inno compilation failed' }
$actual = [Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path $exe).Path)
$actualNumeric = '{0}.{1}.{2}.{3}' -f $actual.FileMajorPart,$actual.FileMinorPart,$actual.FileBuildPart,$actual.FilePrivatePart
Write-Host "Installer version: numeric=$actualNumeric text=$($actual.FileVersion) product=$($actual.ProductVersion); expected=$fileVersion"
if ([version]$actualNumeric -ne [version]$fileVersion) { throw "Installer numeric version mismatch: $actualNumeric vs $fileVersion" }
(Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() + ' *ChronikologioHeritagePreviewSetup.exe' | Set-Content "$exe.sha256" -Encoding ascii
