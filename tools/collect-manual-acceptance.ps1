param(
    [Parameter(Mandatory=$true)][string]$PreviewExe,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedSha256
)
$ErrorActionPreference = 'Stop'
# Explicitly selected executable, read-only. No installation, launch, network, registry or task changes.
$exe = Get-Item -LiteralPath $PreviewExe
if ($exe.PSIsContainer -or $exe.Name -ne 'Chronikologio.Wpf.Preview.exe' -or ($exe.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Select the actual preview executable, not a link.'
}
$hash = (Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne $ExpectedSha256.ToLowerInvariant()) { throw 'Executable hash mismatch. No evidence will be recorded.' }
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
Write-Host 'Record only tests you already performed on this exact binary. Enter P (pass), F (fail), N or blank (not run).'
Write-Host 'The tool does not launch anything or infer a result from the display configuration.'
$results = @()
foreach ($item in $checks.GetEnumerator()) {
    do { $answer = (Read-Host ($item.Value + ' [P/F/N]')).Trim().ToUpperInvariant() } until ($answer -in @('P','F','N',''))
    $status = switch ($answer) { 'P' {'PASS'} 'F' {'FAIL'} default {'NOT RUN'} }
    $results += [ordered]@{ id=$item.Key; status=$status }
}
if ((Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw 'Executable changed during review.' }
$out = Join-Path (Get-Location).Path ('CHRON-MANUAL-' + [Guid]::NewGuid().ToString('N') + '.json')
$report = [ordered]@{
    schemaVersion=1; purpose='owner-reported-manual-evidence-only'; executableSha256=$hash
    fileVersion=$exe.VersionInfo.FileVersion; utc=[DateTime]::UtcNow.ToString('o')
    results=$results; publicReleaseApproved=$false
}
# CreateNew: never overwrite an existing report. No path, personal data or logs included.
$bytes = [Text.Encoding]::UTF8.GetBytes(($report | ConvertTo-Json -Depth 6))
$stream = [IO.File]::Open($out,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
try { $stream.Write($bytes,0,$bytes.Length) } finally { $stream.Dispose() }
Write-Host ('Report: ' + $out)
Write-Host 'No automatic release certification or upload.'
