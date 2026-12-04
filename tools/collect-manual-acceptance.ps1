param(
    [Parameter(Mandatory=$true)][string]$PreviewExe,
    [Parameter(Mandatory=$true)][string]$IdentityManifest
)
$ErrorActionPreference = 'Stop'
# Explicitly selected executable, read-only. No installation, launch, network, registry or task changes.
$exe = Get-Item -LiteralPath $PreviewExe
if ($exe.PSIsContainer -or $exe.Name -ne 'Chronikologio.Wpf.Preview.exe' -or ($exe.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Select the actual preview executable, not a link.'
}
$manifestFile = Get-Item -LiteralPath $IdentityManifest
if ($manifestFile.PSIsContainer -or $manifestFile.Length -gt 16384 -or ($manifestFile.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Invalid identity manifest' }
$manifestHash = (Get-FileHash -LiteralPath $manifestFile.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$identity = Get-Content -LiteralPath $manifestFile.FullName -Raw | ConvertFrom-Json
if ($identity.schemaVersion -ne 1 -or $identity.purpose -ne 'manual-runtime-identity-only' -or $identity.sourceCommit -notmatch '^[0-9a-f]{40}$' -or $identity.auditArtifactSha256 -notmatch '^[0-9a-f]{64}$' -or $identity.publicReleaseApproved -isnot [bool] -or $identity.publicReleaseApproved) { throw 'Invalid identity manifest' }
$required = @('Chronikologio.Wpf.Preview.exe','Chronikologio.Wpf.Preview.dll','Chronikologio.Core.dll','Chronikologio.Ics.dll','Opsis.UI.Wpf.dll')
if (@($identity.files.PSObject.Properties).Count -ne $required.Count) { throw 'Incomplete runtime identity' }
function Read-RuntimeIdentity {
    $observed = [ordered]@{}
    foreach ($name in $required) {
        $pin = $identity.files.PSObject.Properties[$name]
        if ($null -eq $pin -or $pin.Value -notmatch '^[0-9a-f]{64}$') { throw "Invalid runtime pin: $name" }
        $file = Get-Item -LiteralPath (Join-Path $exe.DirectoryName $name)
        if ($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Invalid runtime file: $name" }
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hash -ne $pin.Value.ToLowerInvariant()) { throw "Runtime hash mismatch: $name" }
        $observed[$name] = $hash
    }
    return $observed
}
$pins = Read-RuntimeIdentity
$checks = [ordered]@{
    'fullhd-100-125-150' = 'Full HD at 100%, 125%, 150%'
    '4k-150-200' = 'Physical 4K at 150%, 200%'
    'mixed-monitor-dpi' = 'Move between monitors with different DPI'
    'keyboard' = 'Tab, Shift+Tab, Enter, Escape, visible focus'
    'screen-reader' = 'Narrator or NVDA, Greek and English names'
    'themes-contrast' = 'Dark, light, contrast and system themes'
    'language-region' = 'Greek/English and Greece/Cyprus'
    'small-window' = '850x620 small window'
    'installed-opsis-crawler' = 'Actual installed OPSIS, standalone preview and News Crawler together'
}
Write-Host ('Identity source commit: ' + $identity.sourceCommit)
Write-Host 'Use only a manifest independently obtained from certified CI evidence.'
Write-Host 'Record only tests already performed on this exact runtime. P=pass, F=fail, N or blank=not run.'
Write-Host 'This tool does not launch anything, infer results or certify host/data rights.'
$results = @()
foreach ($item in $checks.GetEnumerator()) {
    do { $answer = (Read-Host ($item.Value + ' [P/F/N]')).Trim().ToUpperInvariant() } until ($answer -in @('P','F','N',''))
    $status = switch ($answer) { 'P' {'PASS'} 'F' {'FAIL'} default {'NOT RUN'} }
    $results += [ordered]@{ id=$item.Key; status=$status }
}
$after = Read-RuntimeIdentity
foreach ($name in $required) { if ($after[$name] -ne $pins[$name]) { throw 'Runtime changed during review' } }
if ((Get-FileHash -LiteralPath $manifestFile.FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne $manifestHash) { throw 'Identity manifest changed during review' }
$out = Join-Path (Get-Location).Path ('CHRON-MANUAL-' + [Guid]::NewGuid().ToString('N') + '.json')
$report = [ordered]@{
    schemaVersion=2; purpose='owner-reported-manual-evidence-only'; sourceCommit=$identity.sourceCommit
    identityManifestSha256=$manifestHash; runtimeFiles=$pins; fileVersion=$exe.VersionInfo.FileVersion
    utc=[DateTime]::UtcNow.ToString('o'); results=$results; publicReleaseApproved=$false
}
$bytes = [Text.Encoding]::UTF8.GetBytes(($report | ConvertTo-Json -Depth 6))
$stream = [IO.File]::Open($out,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
try { $stream.Write($bytes,0,$bytes.Length) } finally { $stream.Dispose() }
Write-Host ('Report: ' + $out)
Write-Host 'No automatic release certification or upload.'
