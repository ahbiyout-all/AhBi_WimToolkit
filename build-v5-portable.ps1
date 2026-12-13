$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$patchNotesPath = Join-Path $root "docs\patch_notes.md"
$patchVersion = Select-String -LiteralPath $patchNotesPath -Pattern '^### v(\d+\.\d+\.\d+)' |
    Select-Object -First 1
if ($null -eq $patchVersion) {
    throw "No semantic version heading was found in docs\patch_notes.md."
}
$version = $patchVersion.Matches[0].Groups[1].Value
$outputDirectory = Join-Path $root "dist"
$bundleName = "AhBi_WimToolkit-Portable-v$version"
$bundleDirectory = Join-Path $outputDirectory $bundleName
$archivePath = "$bundleDirectory.zip"
$applicationPath = Join-Path $outputDirectory "AhBi_WimToolkit-v$version.exe"
$applicationLicense = Join-Path $root "LICENSE"
$thirdPartyNotices = Join-Path $root "THIRD-PARTY-NOTICES.md"
$wimlibSource = Join-Path $root "wimlib"
$portableReadme = Join-Path $root "docs\PORTABLE_README.md"
$compatibilityDoc = Join-Path $root "docs\WINPE_COMPATIBILITY.md"

if ((Test-Path -LiteralPath $bundleDirectory) -or (Test-Path -LiteralPath $archivePath)) {
    throw "Portable output already exists. Move or remove only these versioned outputs before rebuilding: $bundleDirectory and $archivePath"
}
foreach ($requiredPath in @(
        $applicationLicense,
        $thirdPartyNotices,
        (Join-Path $wimlibSource "x64\wimlib-imagex.exe"),
        (Join-Path $wimlibSource "x64\libwim-15.dll"),
        (Join-Path $wimlibSource "x86\wimlib-imagex.exe"),
        (Join-Path $wimlibSource "x86\libwim-15.dll"),
        (Join-Path $wimlibSource "licenses\COPYING.GPLv3.txt"),
        (Join-Path $wimlibSource "licenses\COPYING.LGPL.txt"),
        (Join-Path $wimlibSource "licenses\COPYING.libdivsufsort-lite.txt"),
        (Join-Path $wimlibSource "source\wimlib-1.14.5.tar.gz"),
        $portableReadme,
        $compatibilityDoc
    )) {
    if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "Required portable bundle input is missing: $requiredPath"
    }
}

$buildScript = Join-Path $root "build-v5-auto.bat"
$previousCiValue = $env:CI
try {
    $env:CI = "true"
    & $buildScript --no-pause
    if ($LASTEXITCODE -ne 0) {
        throw "Application build failed with exit code $LASTEXITCODE."
    }
} finally {
    if ($null -eq $previousCiValue) {
        Remove-Item Env:\CI -ErrorAction SilentlyContinue
    } else {
        $env:CI = $previousCiValue
    }
}

if (-not (Test-Path -LiteralPath $applicationPath -PathType Leaf)) {
    throw "Built application was not found: $applicationPath"
}

New-Item -ItemType Directory -Path $bundleDirectory | Out-Null
try {
    Copy-Item -LiteralPath $applicationPath -Destination $bundleDirectory
    Copy-Item -LiteralPath $applicationLicense -Destination $bundleDirectory
    Copy-Item -LiteralPath $thirdPartyNotices -Destination $bundleDirectory
    Copy-Item -LiteralPath $wimlibSource -Destination $bundleDirectory -Recurse
    Copy-Item -LiteralPath $portableReadme -Destination (Join-Path $bundleDirectory "README.md")
    Copy-Item -LiteralPath $compatibilityDoc -Destination (Join-Path $bundleDirectory "WINPE_COMPATIBILITY.md")
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::Open(
        $archivePath,
        [System.IO.Compression.ZipArchiveMode]::Create
    )
    try {
        foreach ($file in Get-ChildItem -LiteralPath $bundleDirectory -File -Recurse) {
            $relativePath = $file.FullName.Substring($bundleDirectory.Length + 1).Replace('\', '/')
            $entry = $archive.CreateEntry("$bundleName/$relativePath", [System.IO.Compression.CompressionLevel]::Optimal)
            $sourceStream = [System.IO.File]::OpenRead($file.FullName)
            try {
                $entryStream = $entry.Open()
                try {
                    $sourceStream.CopyTo($entryStream)
                } finally {
                    $entryStream.Dispose()
                }
            } finally {
                $sourceStream.Dispose()
            }
        }
    } finally {
        $archive.Dispose()
    }
} catch {
    throw "Portable bundle creation failed. Inspect the output directory and archive at $bundleDirectory and $archivePath. $($_.Exception.Message)"
}

Write-Output "Portable directory: $bundleDirectory"
Write-Output "Portable archive:   $archivePath"
