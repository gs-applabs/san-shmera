param([ValidateSet('2.0.0-alpha.2','2.0.0-alpha.3')][string]$PreviousVersion='2.0.0-alpha.2')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$setup = (Resolve-Path 'Output/ChronikologioHeritagePreviewSetup.exe').Path
$hash = ((Get-Content "$setup.sha256" -Raw).Trim() -split '[\s*]+')[0]
if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $hash) { throw 'Installer SHA256 mismatch' }
$dir = Join-Path $env:ProgramFiles 'Chronikologio Heritage Preview'
if (Test-Path $dir) { throw 'Expected clean Program Files preview directory on the test runner' }
$uninstallKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{61F68FA2-4CB8-4D47-91C0-84DB6DE4F117}_is1'
$logs = Join-Path $PWD 'wpf-installer-audit'
New-Item -ItemType Directory -Force $logs | Out-Null
$settingsRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Chronikologio/WpfPreview'
$settings = Join-Path $settingsRoot 'settings.json'
$backup = if (Test-Path $settings) { [IO.File]::ReadAllBytes($settings) } else { $null }
$legacy = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Chronikologio/settings.json'
$legacyHash = if (Test-Path $legacy) { (Get-FileHash $legacy).Hash } else { $null }
New-Item -ItemType Directory -Force $settingsRoot | Out-Null
'{"Language":"el","Region":"gr","Theme":"heritage-dark","Motion":false,"ShowImages":true,"Width":850,"Height":620,"Maximized":false}' | Set-Content $settings -Encoding utf8
$settingsHash = (Get-FileHash $settings).Hash
[xml]$project = Get-Content 'src/Chronikologio.Wpf/Chronikologio.Wpf.csproj' -Raw
$versionNodes = @($project.SelectNodes('/Project/PropertyGroup/Version'))
$fileVersionNodes = @($project.SelectNodes('/Project/PropertyGroup/FileVersion'))
if ($versionNodes.Count -ne 1 -or $fileVersionNodes.Count -ne 1) { throw 'Expected exactly one Heritage version and file version' }
$version = $versionNodes[0].InnerText
$fileVersion = $fileVersionNodes[0].InnerText
$privateFixture = Join-Path $settingsRoot 'personal-calendar.json'
$privateBackup = if (Test-Path $privateFixture) { [IO.File]::ReadAllBytes($privateFixture) } else { $null }
# Test byte-for-byte retention of an isolated private calendar, without importing any real data.
'{"Version":1,"Revision":"fixture-alpha-upgrade","Events":[{"Id":"39dced17-9d79-4455-ad43-b1210e3c9f84","Date":"2026-03-25","Title":"Synthetic retention fixture","Kind":4,"Yearly":false,"Notes":"synthetic private note"}]}' | Set-Content -LiteralPath $privateFixture -Encoding utf8
$privateHash = (Get-FileHash -LiteralPath $privateFixture).Hash
function Invoke-Setup([string]$phase,[string]$installer=$setup,[string]$expectedVersion=$version,[switch]$Repair) {
    $arguments=@('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',("/LOG=`"$logs/$phase.log`""))
    if ($Repair) { $arguments += '/REPAIR=1' }
    $proc = Start-Process $installer -ArgumentList $arguments -PassThru -Wait
    if ($proc.ExitCode -ne 0) { throw "Setup $phase failed: $($proc.ExitCode)" }
    if ((Get-FileHash $settings).Hash -ne $settingsHash) { throw "Settings modified by $phase" }
    if ((Get-FileHash -LiteralPath $privateFixture).Hash -ne $privateHash) { throw "Private calendar modified by $phase" }
    $registered = Get-ItemProperty -LiteralPath $uninstallKey -ErrorAction Stop
    if ($registered.InstallLocation.TrimEnd('\') -ne $dir.TrimEnd('\')) { throw 'Unexpected machine-wide install location' }
    if ($registered.DisplayVersion -ne $expectedVersion) { throw "Unexpected version: $($registered.DisplayVersion)" }
}
try {
    $oldSetup=(Resolve-Path 'previous-heritage/ChronikologioHeritagePreviewSetup.exe').Path
    $oldHash=((Get-Content "$oldSetup.sha256" -Raw).Trim() -split '[\s*]+')[0]
    if ((Get-FileHash $oldSetup -Algorithm SHA256).Hash -ne $oldHash) { throw 'Previous installer SHA256 mismatch' }
    Invoke-Setup 'previous-install' $oldSetup $previousVersion
    $exe = Join-Path $dir 'Chronikologio.exe'
    $oldDll=@('Chronikologio.Wpf.Preview.dll','Chronikologio.UI.dll','Chronikologio.dll') | ForEach-Object { Join-Path $dir $_ } | Where-Object { Test-Path $_ } | Select-Object -First 1
    $oldDllHash=(Get-FileHash $oldDll).Hash
    $marker=Join-Path $dir 'user-retention-fixture.txt'
    'unmanaged test file' | Set-Content -LiteralPath $marker
    $markerHash=(Get-FileHash $marker).Hash
    # Explicit repair cannot be used to upgrade a registered older version.
    $denied=Start-Process $setup -ArgumentList '/REPAIR=1','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',("/LOG=`"$logs/repair-wrong-version.log`"") -PassThru -Wait
    if ($denied.ExitCode -eq 0 -or (Get-ItemProperty -LiteralPath $uninstallKey).DisplayVersion -ne $previousVersion -or (Get-FileHash -LiteralPath $oldDll).Hash -ne $oldDllHash) { throw 'Version-changing repair was not rejected' }
    if ((Get-FileHash -LiteralPath $settings).Hash -ne $settingsHash -or (Get-FileHash -LiteralPath $privateFixture).Hash -ne $privateHash) { throw 'Denied repair changed private data' }
    Invoke-Setup 'upgrade'
    python tools/compare_installed_payload.py --publish dist-wpf/app --installed "$dir" --out "$logs/installed-payload.json"
    if ($LASTEXITCODE -ne 0) { throw 'Installed exact payload integrity failed' }
    $installedVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $dir 'Chronikologio.dll'))
    if ($installedVersion.FileVersion -ne $fileVersion -or (($installedVersion.ProductVersion -split '\+')[0] -ne $version)) { throw 'Installed assembly version mismatch' }
    if ((Get-FileHash (Join-Path $dir 'Chronikologio.dll')).Hash -eq $oldDllHash) { throw 'Upgrade did not replace app assembly' }
    if ((Get-FileHash $marker).Hash -ne $markerHash) { throw 'Upgrade changed unmanaged file' }
    if (!(Test-Path $exe) -or !(Test-Path (Join-Path $dir 'data/media.pack'))) { throw 'Installed app or packed media missing' }
    $p = Start-Process $exe -ArgumentList '--smoke-installed' -PassThru
    try {
        if (!$p.WaitForExit(120000)) { throw 'Installed smoke timeout' }
        if ($p.ExitCode -ne 0) { throw "Installed smoke failed: $($p.ExitCode)" }
    } finally { if (!$p.HasExited) { $p.Kill() }; $p.Dispose() }
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ChronDpiAudit {
    [DllImport("shcore.dll")] public static extern int GetProcessDpiAwareness(IntPtr process, out int awareness);
}
'@
    $timer=[Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $exe -PassThru
    try {
        do { Start-Sleep -Milliseconds 200; $p.Refresh(); if ($p.HasExited) { throw 'Normal app exited' } } until ($p.MainWindowHandle -ne 0 -or $timer.Elapsed.TotalSeconds -ge 30)
        if (!$p.MainWindowHandle -or $p.MainWindowTitle -notmatch 'Χρονικολόγιο 2.0|Chronikologio 2.0') { throw 'Main window not detected' }
        $awareness=0
        $hr=[ChronDpiAudit]::GetProcessDpiAwareness($p.Handle,[ref]$awareness)
        if ($hr -ne 0 -or $awareness -ne 2) { throw "Installed app not per-monitor DPI aware: hr=$hr awareness=$awareness" }
        @{processDpiAwareness=$awareness;note='Per-monitor awareness; API does not distinguish v1 from v2'} | ConvertTo-Json | Set-Content (Join-Path $logs 'dpi.json')
        $startup=$timer.ElapsedMilliseconds
        $samples=@()
        for ($i=0;$i -lt 20;$i++) {
            $p.Refresh();$cpu=$p.TotalProcessorTime.TotalMilliseconds;$clock=[Diagnostics.Stopwatch]::StartNew()
            Start-Sleep -Seconds 30
            $p.Refresh();if($p.HasExited -or !$p.Responding){throw 'Idle app not responsive'}
            $samples += [ordered]@{cpuPercentOneCore=100*($p.TotalProcessorTime.TotalMilliseconds-$cpu)/$clock.ElapsedMilliseconds;privateBytes=$p.PrivateMemorySize64;workingSetBytes=$p.WorkingSet64;handles=$p.HandleCount;threads=$p.Threads.Count}
            @{startupMs=$startup;samples=$samples} | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $logs 'resources.json')
        }
        @{startupMs=$startup;samples=$samples} | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $logs 'resources.json')
        $warm=@($samples | Select-Object -Skip 4)
        $base=$warm[0];$last=$warm[-1]
        if ($last.privateBytes -gt ($base.privateBytes + 64MB)) { throw 'Sustained private memory growth above 64 MiB' }
        if ($last.handles -gt ($base.handles + 80)) { throw 'Sustained handle growth' }
        if ($last.threads -gt ($base.threads + 12)) { throw 'Sustained thread growth' }
        if (@($warm | Where-Object { $_.cpuPercentOneCore -gt 5 }).Count -gt 1) { throw 'Sustained idle CPU above budget' }
        [void]$p.CloseMainWindow()
        if (!$p.WaitForExit(10000)) { throw 'Graceful shutdown timeout' }
    } finally { if (!$p.HasExited) { $p.Kill() }; $p.Dispose() }
    $currentSettings=Get-Content $settings -Raw | ConvertFrom-Json
    if ($currentSettings.Language -ne 'el' -or $currentSettings.Region -ne 'gr' -or $currentSettings.Theme -ne 'heritage-dark' -or $currentSettings.Motion -or !$currentSettings.ShowImages) { throw 'Normal launch changed preference values' }
    $settingsHash=(Get-FileHash $settings).Hash
    # Reuse the published exact payload and existing private-calendar fixture.
    $dll=Join-Path $dir 'Chronikologio.dll'
    $poster=Join-Path $dir 'Assets/intro/poster-clean.png'
    $dllHash=(Get-FileHash -LiteralPath $dll).Hash
    [IO.File]::AppendAllText($dll,'R41 disposable repair corruption fixture')
    Remove-Item -LiteralPath $poster
    if ((Get-FileHash -LiteralPath $dll).Hash -eq $dllHash -or (Test-Path $poster)) { throw 'Repair damage fixture failed' }
    Invoke-Setup 'repair' -Repair
    python tools/compare_installed_payload.py --publish dist-wpf/app --installed "$dir" --out "$logs/repaired-payload.json"
    if ($LASTEXITCODE -ne 0) { throw 'Repair exact payload restoration failed' }
    if ((Get-FileHash -LiteralPath $marker).Hash -ne $markerHash) { throw 'Repair changed unmanaged file' }
    # A same-version repair request cannot redirect the registered installation.
    $wrongDir=Join-Path $env:ProgramFiles ('Chronikologio-repair-refused-' + [Guid]::NewGuid().ToString('N'))
    $denied=Start-Process $setup -ArgumentList '/REPAIR=1','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',("/DIR=`"$wrongDir`""),("/LOG=`"$logs/repair-wrong-location.log`"") -PassThru -Wait
    if ($denied.ExitCode -eq 0 -or (Test-Path -LiteralPath $wrongDir) -or (Get-ItemProperty -LiteralPath $uninstallKey).InstallLocation.TrimEnd('\') -ne $dir.TrimEnd('\')) { throw 'Wrong-location repair was not rejected' }
    if ((Get-FileHash -LiteralPath $settings).Hash -ne $settingsHash -or (Get-FileHash -LiteralPath $privateFixture).Hash -ne $privateHash) { throw 'Denied repair changed private data' }
    Invoke-Setup 'repair-repeat' -Repair
    python tools/compare_installed_payload.py --publish dist-wpf/app --installed "$dir" --out "$logs/repaired-repeat-payload.json"
    if ($LASTEXITCODE -ne 0) { throw 'Repeated repair exact payload integrity failed' }
    $p=Start-Process $exe -ArgumentList '--smoke-installed' -PassThru
    try {
        if (!$p.WaitForExit(120000) -or $p.ExitCode -ne 0) { throw 'Repaired installed smoke failed' }
    } finally { if (!$p.HasExited) { $p.Kill() }; $p.Dispose() }
    if ((Get-FileHash -LiteralPath $settings).Hash -ne $settingsHash -or (Get-FileHash -LiteralPath $privateFixture).Hash -ne $privateHash) { throw 'Repaired smoke changed private data' }
    'PASS: same-version repair restored exact payload; repeat and installed smoke passed; settings/private calendar unchanged' | Set-Content (Join-Path $logs 'repair-result.txt')
    # Synthetic scheduler fixtures on the isolated CI runner: exact owned task and
    # a similarly named task with a different action; only the former may be removed.
    $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $taskName="GSAppLabs-Chronikologio-Heritage-Reminder-$sid"
    $foreignName="GSAppLabs-Chronikologio-Heritage-Reminder-S-1-5-18"
    if ((Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) -or (Get-ScheduledTask -TaskName $foreignName -ErrorAction SilentlyContinue)) { throw 'Expected isolated reminder task names' }
    $principal=New-ScheduledTaskPrincipal -UserId $sid -LogonType Interactive -RunLevel Limited
    $action=New-ScheduledTaskAction -Execute $exe -Argument '--daily-reminder'
    $foreignAction=New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\cmd.exe" -Argument '/c exit 0'
    $trigger=New-ScheduledTaskTrigger -Once -At (Get-Date).AddDays(1)
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Principal $principal | Out-Null
    $createdOwnedReminder=$true
    Register-ScheduledTask -TaskName $foreignName -Action $foreignAction -Trigger $trigger -Principal $principal | Out-Null
    $createdForeignReminder=$true
    # Exercise the actual installed task action with isolated synthetic due-today data.
    # Preserve exact settings/calendar bytes for the subsequent uninstall-retention gate.
    $savedSettingsBytes=[IO.File]::ReadAllBytes($settings)
    $savedPrivateBytes=[IO.File]::ReadAllBytes($privateFixture)
    $reminderProcess=$null
    try {
        $prefs=Get-Content $settings -Raw | ConvertFrom-Json
        $prefs | Add-Member -NotePropertyName DailyPersonalReminder -NotePropertyValue $true -Force
        $prefs.Language='en'
        [IO.File]::WriteAllText($settings,($prefs | ConvertTo-Json -Depth 10))
        $today=(Get-Date).ToString('yyyy-MM-dd',[Globalization.CultureInfo]::InvariantCulture)
        $fixture=@{Version=1;Revision='synthetic-reminder-e2e';Events=@(@{Id='39dced17-9d79-4455-ad43-b1210e3c9f84';Date=$today;Title='Synthetic reminder';Kind=4;Yearly=$false;Notes='synthetic not displayed'})}
        [IO.File]::WriteAllText($privateFixture,($fixture | ConvertTo-Json -Depth 10))
        $existingIds=@(Get-Process -Name 'Chronikologio' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Id)
        Start-ScheduledTask -TaskName $taskName
        $watch=[Diagnostics.Stopwatch]::StartNew()
        do {
            Start-Sleep -Milliseconds 500
            $reminderProcess=Get-Process -Name 'Chronikologio' -ErrorAction SilentlyContinue | Where-Object {
                $_.Id -notin $existingIds -and $_.Path -eq $exe -and $_.MainWindowTitle -eq 'Personal reminders'
            } | Select-Object -First 1
        } until ($reminderProcess -or $watch.Elapsed.TotalSeconds -ge 30)
        if (!$reminderProcess) { throw 'Scheduled reminder window not detected' }
        @{title=$reminderProcess.MainWindowTitle;elapsedMs=$watch.ElapsedMilliseconds;task=$taskName} | ConvertTo-Json | Set-Content (Join-Path $logs 'reminder.json')
        [void]$reminderProcess.CloseMainWindow()
        if (!$reminderProcess.WaitForExit(10000)) { throw 'Scheduled reminder did not close' }
    } finally {
        Stop-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
        if ($reminderProcess -and !$reminderProcess.HasExited) { $reminderProcess.Kill() }
        [IO.File]::WriteAllBytes($settings,$savedSettingsBytes)
        [IO.File]::WriteAllBytes($privateFixture,$savedPrivateBytes)
    }
    if ((Get-FileHash $settings).Hash -ne $settingsHash -or (Get-FileHash -LiteralPath $privateFixture).Hash -ne $privateHash) { throw 'Reminder test fixture restoration failed' }
    $uninstaller=Get-ChildItem $dir -Filter 'unins*.exe' | Select-Object -First 1
    if (!$uninstaller) { throw 'Uninstaller missing' }
    $p=Start-Process $uninstaller.FullName -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',("/LOG=`"$logs/uninstall.log`"") -PassThru -Wait
    if ($p.ExitCode -ne 0 -or (Test-Path $exe) -or (Test-Path -LiteralPath $uninstallKey)) { throw 'Uninstall failed' }
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) { throw 'Owned reminder task survived uninstall' }
    if (!(Get-ScheduledTask -TaskName $foreignName -ErrorAction SilentlyContinue)) { throw 'Uninstall removed unrelated task' }
    if ((Get-FileHash $settings).Hash -ne $settingsHash) { throw 'Settings lost or modified' }
    if ((Get-FileHash -LiteralPath $privateFixture).Hash -ne $privateHash) { throw 'Private calendar lost or modified' }
    if ((Get-FileHash $marker).Hash -ne $markerHash) { throw 'Uninstall changed unmanaged file' }
    # Explicit repair after uninstall must fail, not create a new installation.
    $denied=Start-Process $setup -ArgumentList '/REPAIR=1','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',("/LOG=`"$logs/repair-absent.log`"") -PassThru -Wait
    if ($denied.ExitCode -eq 0 -or (Test-Path $exe) -or (Test-Path -LiteralPath $uninstallKey)) { throw 'Repair without installed identity was not rejected' }
    if ((Get-FileHash -LiteralPath $settings).Hash -ne $settingsHash -or (Get-FileHash -LiteralPath $privateFixture).Hash -ne $privateHash) { throw 'Denied repair changed private data' }
    Remove-Item -LiteralPath $marker
    $after = if (Test-Path $legacy) { (Get-FileHash $legacy).Hash } else { $null }
    if ($after -ne $legacyHash) { throw 'Legacy settings changed' }
    "PASS: verified $previousVersion to $version Program Files upgrade, version match, HKLM registration, unmanaged file and private calendar retention, installed smoke, normal launch, graceful close, same-version repair, repeat repair, rejected version/location/absent repair, uninstall and settings retention" | Set-Content (Join-Path $logs 'result.txt')
 } finally {
    if ($createdOwnedReminder) { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue }
    if ($createdForeignReminder) { Unregister-ScheduledTask -TaskName $foreignName -Confirm:$false -ErrorAction SilentlyContinue }
    if ($null -ne $backup) { [IO.File]::WriteAllBytes($settings,$backup) } elseif (Test-Path $settings) { Remove-Item $settings }
    if ($null -ne $privateBackup) { [IO.File]::WriteAllBytes($privateFixture,$privateBackup) } elseif (Test-Path $privateFixture) { Remove-Item -LiteralPath $privateFixture }
}
