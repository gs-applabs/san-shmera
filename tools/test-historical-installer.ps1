$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true'){throw 'CI-only internal installer test'}
Set-Location (Split-Path -Parent $PSScriptRoot)
$stage=Join-Path $PWD 'source-staging/historical-review-app'
$logs=Join-Path $PWD 'wpf-resource-audit'
python tools/stage_historical_installer.py --publish dist-wpf/app --inventory wpf-resource-audit/embedded-resources.json --notices wpf-resource-audit/notices/THIRD-PARTY-NOTICES-REVIEW.txt --calendar source-staging/calendar.zip --media source-staging/media.zip --out $stage --report wpf-resource-audit/historical-scope.json
if($LASTEXITCODE -ne 0){throw 'Historical staging failed'}
$iscc = @("$env:LOCALAPPDATA\Programs",$env:ProgramFiles,${env:ProgramFiles(x86)}) | Where-Object { $_ -and (Test-Path $_) } | ForEach-Object { Get-ChildItem $_ -Directory -Filter 'Inno Setup*' -ErrorAction SilentlyContinue } | ForEach-Object { Join-Path $_.FullName 'ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if(!$iscc){choco install innosetup -y --no-progress; if($LASTEXITCODE -ne 0){throw 'Inno installation failed'}
    $iscc = @("$env:LOCALAPPDATA\Programs",$env:ProgramFiles,${env:ProgramFiles(x86)}) | Where-Object { $_ -and (Test-Path $_) } | ForEach-Object { Get-ChildItem $_ -Directory -Filter 'Inno Setup*' -ErrorAction SilentlyContinue } | ForEach-Object { Join-Path $_.FullName 'ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if(!$iscc){throw 'Missing Inno compiler'}
& $iscc /Q installer/ChronikologioHistoricalReview.iss
if($LASTEXITCODE -ne 0){throw 'Historical installer compile failed'}
$setup=(Resolve-Path 'source-staging/historical-review-installer/ChronikologioHistoricalReviewSetup.exe').Path
$dir=Join-Path $env:RUNNER_TEMP ('Chronikologio-historical-'+[Guid]::NewGuid().ToString('N'))
if(Test-Path $dir){throw 'Expected empty test path'}
$proc=Start-Process $setup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',("/DIR=`"$dir`"") -PassThru -Wait
if($proc.ExitCode -ne 0){throw 'Limited setup failed'}
try {
    python tools/compare_installed_payload.py --publish $stage --installed "$dir" --out "$logs/historical-installed.json"
    if($LASTEXITCODE -ne 0){throw 'Limited installed payload mismatch'}
    $audit=Get-Content "$logs/historical-installed.json" -Raw | ConvertFrom-Json
    $extra=@($audit.extraFiles | Where-Object { $_.path -notmatch '^unins[0-9]+\.(exe|dat)$' })
    if($extra.Count -ne 0){throw 'Unexpected installed file'}
    $exe=Join-Path $dir 'Chronikologio.Wpf.Preview.exe'
    $denied=Start-Process $exe -PassThru
    try {if(!$denied.WaitForExit(10000)){throw 'Normal launch was not blocked'};if($denied.ExitCode -ne 2){throw 'Normal launch must return 2'}}finally{if(!$denied.HasExited){$denied.Kill()};$denied.Dispose()}
    $p=Start-Process $exe -ArgumentList '--smoke-limited-data' -PassThru
    try {if(!$p.WaitForExit(60000)){throw 'Limited data smoke timeout'};if($p.ExitCode -ne 0){throw "Limited data smoke failed: $($p.ExitCode)"}}finally{if(!$p.HasExited){$p.Kill()};$p.Dispose()}
    $uninstaller=Get-ChildItem -LiteralPath $dir -Filter 'unins*.exe' | Select-Object -First 1
    if(!$uninstaller){throw 'Missing limited uninstaller'}
    $u=Start-Process $uninstaller.FullName -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru -Wait
    if($u.ExitCode -ne 0 -or (Test-Path $exe)){throw 'Limited uninstall failed'}
    @{purpose='historical-internal-installer-test-only';publicReleaseApproved=$false;installerSha256=(Get-FileHash $setup -Algorithm SHA256).Hash;calendarRows=80;mediaFiles=5;calendarLinkedImages=1;installedIntegrity='PASS';dataSmoke='PASS';uninstall='PASS'} | ConvertTo-Json | Set-Content "$logs/historical-installer-result.json"
} finally {
    # Never recursively delete an unknown install location; CI runner is disposable.
}
