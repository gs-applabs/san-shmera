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
    # In the current development line the ZIP must also contain the exact certified shared library.
    $ui = @(Get-ChildItem -LiteralPath $stage -Recurse -File -Filter 'Opsis.UI.dll')
    if ($ui.Count -ne 1) { throw "Expected one packaged Opsis.UI.dll; found $($ui.Count)" }
    $uiPath = $ui[0].FullName
    $uiAssembly = [Reflection.AssemblyName]::GetAssemblyName($uiPath)
    $uiFile = [Diagnostics.FileVersionInfo]::GetVersionInfo($uiPath).FileVersion
    $uiSha = (Get-FileHash -LiteralPath $uiPath -Algorithm SHA256).Hash
    if ($uiAssembly.Name -ne 'Opsis.UI' -or $uiAssembly.Version.ToString() -ne '0.1.0.0' -or
        $uiFile -ne '0.6.1.0' -or $uiSha -ne '73348D684F16F508402CD488F56E71F5779A9E33E325A2518B7924D647231095') {
        throw 'Uncertified shared UI in Chronikologio plugin ZIP; do not distribute'
    }
    $sha = (Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash
    [pscustomobject]@{packageSha256=$sha; assemblyName=$identity.Name; assemblyVersion=$identity.Version.ToString(); fileVersion=$fileVersion; productVersion=$productVersion; uiAssemblyVersion=$uiAssembly.Version.ToString(); uiFileVersion=$uiFile; uiSha256=$uiSha} | ConvertTo-Json
    if ($identity.Name -ne 'Chronikologio.OpsisPlugin' -or $identity.Version.ToString() -ne '1.0.0.0' -or $fileVersion -ne '1.0.0.0') {
        throw 'Chronikologio package ABI mismatch; do not distribute'
    }
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
