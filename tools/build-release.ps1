param(
    # The data folder that is shipped. Default: the repository data.
    [string]$DataDir = 'data',
    [string]$Python = 'python'
)
# Builds the released Chronikologio: the WPF program, the Opsis plugin, the installer and the plugin ZIP, each with its SHA-256.
# Result: Output\ChronikologioSetup.exe and Output\Chronikologio-Plugin.zip
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
if (!$env:ChronNet) { $env:ChronNet = '11.0' }
$DataDir = (Resolve-Path -LiteralPath $DataDir).Path
$app = Join-Path $PWD 'dist/app'
$plugin = Join-Path $PWD 'dist/plugin'
if (Test-Path dist) { Remove-Item dist -Recurse -Force }
New-Item -ItemType Directory -Force Output | Out-Null

dotnet publish src/Chronikologio.Wpf -c Release -r win-x64 --self-contained false -o $app --source "$env:USERPROFILE\.nuget\packages"
if ($LASTEXITCODE -ne 0) { throw 'WPF publish failed' }
# Atlas and museum: the validated snapshots (hashes and attribution in their manifests), beside the data folder.
Copy-Item cultural-data (Join-Path $app 'cultural-data') -Recurse
$evidence = Join-Path $app 'source-evidence/giga2-46571820545'
New-Item -ItemType Directory -Force $evidence | Out-Null
Copy-Item source-evidence/giga2-46571820545/met.json, source-evidence/giga2-46571820545/manifest.json $evidence
Copy-Item $DataDir (Join-Path $app 'data') -Recurse

$output = 'src/Chronikologio.OpsisPlugin/bin/Release'
if (Test-Path $output) { Remove-Item $output -Recurse -Force }
dotnet build src/Chronikologio.OpsisPlugin/Chronikologio.OpsisPlugin.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed' }
Copy-Item "$output/net$($env:ChronNet)-windows" $plugin -Recurse
# The contract DLL belongs to Opsis (it is loaded from Opsis, never from the plugin folder).
Remove-Item (Join-Path $plugin 'OpsisNewsCrawler.Plugin.Abstractions.dll') -ErrorAction SilentlyContinue
Remove-Item (Join-Path $plugin 'data') -Recurse -Force
Copy-Item $DataDir (Join-Path $plugin 'data') -Recurse

Get-ChildItem $app, $plugin -Filter '*.pdb' -Recurse | Remove-Item
& $Python tools/pack_media.py (Join-Path $app 'data') --remove-loose --cleanup-manifest dist/legacy-cleanup.txt
if ($LASTEXITCODE -ne 0) { throw 'Data packing failed' }
& $Python tools/pack_media.py (Join-Path $plugin 'data') --remove-loose
if ($LASTEXITCODE -ne 0) { throw 'Plugin data packing failed' }

$iscc = @("$env:LOCALAPPDATA\Programs", $env:ProgramFiles, ${env:ProgramFiles(x86)}) | Where-Object { $_ -and (Test-Path $_) } |
    ForEach-Object { Get-ChildItem $_ -Directory -Filter 'Inno Setup*' -ErrorAction SilentlyContinue } | Sort-Object Name -Descending |
    ForEach-Object { Join-Path $_.FullName 'ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (!$iscc) { throw 'Inno Setup compiler not found' }
& $iscc /Q installer/Chronikologio.iss
if ($LASTEXITCODE -ne 0) { throw 'Inno compilation failed' }

$zip = 'Output/Chronikologio-Plugin.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $plugin '*') -DestinationPath $zip
foreach ($name in 'ChronikologioSetup.exe', 'Chronikologio-Plugin.zip') {
    (Get-FileHash "Output/$name" -Algorithm SHA256).Hash.ToLowerInvariant() + " *$name" | Set-Content "Output/$name.sha256" -Encoding ascii
}
Get-Content Output/ChronikologioSetup.exe.sha256, Output/Chronikologio-Plugin.zip.sha256
