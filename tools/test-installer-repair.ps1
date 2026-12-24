# Repair lifecycle of the production installer (R41-INSTALL-REPAIR, REPAIR-07).
# It installs, damages and uninstalls the product, so it runs only on a disposable machine
# (Windows Sandbox or a CI runner). Usage: test-installer-repair.ps1 -Setup <ChronikologioSetup.exe> -Logs <folder>
param(
    [Parameter(Mandatory)][string]$Setup,
    [Parameter(Mandatory)][string]$Logs
)
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -and -not $env:CI) { throw 'Refusing to run outside a disposable machine' }
New-Item -ItemType Directory -Force $Logs | Out-Null
$result = Join-Path $Logs 'repair-result.txt'
$dir = Join-Path $env:ProgramFiles 'Chronikologio'
$key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{B7C4E2A1-5D3F-4E8A-9C61-2F0A8D7E4B93}_is1'
$icon = Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'Χρονικολόγιο.lnk'
$checks = New-Object System.Collections.Generic.List[string]

function Run-Setup([string]$phase, [string[]]$extra) {
    $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$Logs\$phase.log`"") + $extra
    (Start-Process $Setup -ArgumentList $arguments -PassThru -Wait).ExitCode
}
function Payload {
    # every installed file except the uninstaller's own data, which every setup run rewrites
    $map = @{}
    Get-ChildItem -LiteralPath $dir -Recurse -File | Where-Object Name -notlike 'unins*' |
        ForEach-Object { $map[$_.FullName.Substring($dir.Length + 1)] = (Get-FileHash -LiteralPath $_.FullName).Hash }
    $map
}
function Same-Payload($expected, $label) {
    $now = Payload
    $bad = @($expected.Keys | Where-Object { $now[$_] -ne $expected[$_] })
    if ($bad.Count -or $now.Count -ne $expected.Count) { throw "$label payload differs: $($bad.Count) changed or missing, $($now.Count)/$($expected.Count) files" }
}
function Check([bool]$ok, [string]$label) {
    if (-not $ok) { throw "FAIL: $label" }
    $checks.Add($label); "PASS: $label" | Add-Content $result
}

try {
    "setup $((Get-FileHash $Setup).Hash)" | Set-Content $result
    Check ((Run-Setup 'absent' @('/REPAIR=1')) -ne 0 -and -not (Test-Path $dir) -and -not (Test-Path $key)) 'repair without an installation is refused'

    Check ((Run-Setup 'install' @('/TASKS=desktopicon', '/LANG=english')) -eq 0 -and (Test-Path "$dir\Chronikologio.exe") -and (Test-Path $icon)) 'fresh install with desktop shortcut'
    $expected = Payload

    $fixtures = @(
        (Join-Path $env:APPDATA 'Chronikologio\settings.json'),
        (Join-Path $env:LOCALAPPDATA 'Chronikologio\WpfPreview\personal-calendar.json'),
        (Join-Path $env:LOCALAPPDATA 'Chronikologio\WpfPreview\settings.json'),
        (Join-Path $env:APPDATA 'Opsis\plugin-trust.json'))
    foreach ($f in $fixtures) { New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null; "synthetic retention fixture $f" | Set-Content -LiteralPath $f -Encoding utf8 }
    $private = @($fixtures | ForEach-Object { (Get-FileHash -LiteralPath $_).Hash }) -join ','
    function Private-Same { (@($fixtures | ForEach-Object { (Get-FileHash -LiteralPath $_).Hash }) -join ',') -eq $private }

    Remove-Item -LiteralPath "$dir\Chronikologio.Core.dll", $icon
    [IO.File]::WriteAllBytes("$dir\Chronikologio.exe", [byte[]](1, 2, 3))
    Remove-Item -LiteralPath "$dir\data\texts.pack"
    Check ((Run-Setup 'repair' @('/REPAIR=1')) -eq 0) 'repair of a damaged installation succeeds'
    Same-Payload $expected 'repair'
    Check $true 'repair restores every installed file byte for byte (SHA-256)'
    Check (Test-Path $icon) 'repair restores the chosen desktop shortcut'
    Check (Private-Same) 'repair keeps calendar, settings and plugin approval fixtures'
    Check (-not (Get-Process Chronikologio -ErrorAction SilentlyContinue)) 'repair does not start the program or the introduction'

    Check ((Run-Setup 'repair-repeat' @('/REPAIR')) -eq 0 -and (Private-Same)) 'repeated repair succeeds'
    Same-Payload $expected 'repeated repair'

    $wrong = Join-Path $env:ProgramData 'chron-wrong'
    Check ((Run-Setup 'wrong-folder' @('/REPAIR=1', "/DIR=`"$wrong`"")) -ne 0 -and -not (Test-Path $wrong)) 'repair into another folder is refused'

    $version = (Get-ItemProperty -LiteralPath $key).DisplayVersion
    Set-ItemProperty -LiteralPath $key -Name DisplayVersion -Value '1.2.1'
    Check ((Run-Setup 'wrong-version' @('/REPAIR=1')) -ne 0) 'repair of another version is refused'
    Same-Payload $expected 'refused version'
    Set-ItemProperty -LiteralPath $key -Name DisplayVersion -Value $version

    $locked = [IO.File]::Open("$dir\Chronikologio.Core.dll", 'Open', 'Read', 'None')
    try { $code = Run-Setup 'locked' @('/REPAIR=1') } finally { $locked.Close() }
    Check ($code -ne 0 -and (Private-Same)) 'repair with a locked file reports failure'
    Check ((Run-Setup 'after-locked' @('/REPAIR=1')) -eq 0) 'repair succeeds after the file is released'
    Same-Payload $expected 'repair after lock'

    $app = Start-Process "$dir\Chronikologio.exe" -ArgumentList '--smoke-installed' -PassThru
    Check ($app.WaitForExit(180000) -and $app.ExitCode -eq 0) 'repaired program passes its installed smoke'
    Check (Private-Same) 'smoke leaves the fixtures unchanged'

    $uninstall = (Start-Process "$dir\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait).ExitCode
    Start-Sleep -Seconds 5
    Check ($uninstall -eq 0 -and -not (Test-Path "$dir\Chronikologio.exe") -and -not (Test-Path $key)) 'uninstall removes the program'
    Check ((Test-Path -LiteralPath $fixtures[1]) -and (Test-Path -LiteralPath $fixtures[2])) 'uninstall keeps the personal calendar and settings'
    "OVERALL PASS ($($checks.Count) checks)" | Add-Content $result
} catch {
    "OVERALL FAIL: $($_.Exception.Message)" | Add-Content $result
    exit 1
}
