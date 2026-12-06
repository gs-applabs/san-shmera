param([Parameter(Mandatory=$true)][string]$Package,[string]$ExpectedProductVersion)
$ErrorActionPreference = 'Stop'
$packagePath = (Resolve-Path -LiteralPath $Package).Path
$stage = Join-Path ([IO.Path]::GetTempPath()) ('chron-abi-' + [Guid]::NewGuid().ToString('N'))
try {
    Expand-Archive -LiteralPath $packagePath -DestinationPath $stage
    $entries = @(Get-ChildItem -LiteralPath $stage -Recurse -File -Filter 'Chronikologio.OpsisPlugin.dll')
    if ($entries.Count -ne 1) { throw "Expected exactly one Chronikologio entrypoint; found $($entries.Count)" }
    $dll = $entries[0].FullName
    $identity = [Reflection.AssemblyName]::GetAssemblyName($dll)
    $versionInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($dll)
    $fileVersion = $versionInfo.FileVersion
    $productVersion = ($versionInfo.ProductVersion -split '\+')[0]
    if ($ExpectedProductVersion -and $productVersion -ne $ExpectedProductVersion) {
        throw "Chronikologio product version mismatch: $productVersion / $ExpectedProductVersion"
    }
    $sha = (Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash
    [pscustomobject]@{packageSha256=$sha; assemblyName=$identity.Name; assemblyVersion=$identity.Version.ToString(); fileVersion=$fileVersion; productVersion=$productVersion} | ConvertTo-Json
    if ($identity.Name -ne 'Chronikologio.OpsisPlugin' -or $identity.Version.ToString() -ne '1.0.0.0' -or $fileVersion -ne '1.0.0.0') {
        throw 'Chronikologio package ABI mismatch; do not distribute'
    }
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
