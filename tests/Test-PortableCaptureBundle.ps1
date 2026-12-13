param(
    [string]$BundlePath,
    [string]$SourcePath = (Join-Path $PSScriptRoot "..\WimSplitter-v5.cs")
)

$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

$root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$patchNotes = [System.IO.File]::ReadAllText((Join-Path $root "docs\patch_notes.md"))
$versionMatch = [regex]::Match($patchNotes, '(?m)^### v(\d+\.\d+\.\d+)')
Assert-True $versionMatch.Success "The patch-notes semantic version heading was not found."
$version = $versionMatch.Groups[1].Value
if ([string]::IsNullOrWhiteSpace($BundlePath)) {
    $BundlePath = Join-Path $root "dist\AhBi_WimToolkit-Portable-v$version"
}
$bundleDirectory = [System.IO.Path]::GetFullPath($BundlePath)
$appPath = Join-Path $bundleDirectory "AhBi_WimToolkit-v$version.exe"
$bundleWimlib = Join-Path $bundleDirectory "wimlib"
$sourceWimlib = Join-Path $root "wimlib"
$archivePath = "$bundleDirectory.zip"

Assert-True (Test-Path -LiteralPath $appPath -PathType Leaf) "Portable app is missing from the bundle."
Assert-True (Test-Path -LiteralPath (Join-Path $bundleDirectory "LICENSE") -PathType Leaf) "Portable app license is missing."
Assert-True (Test-Path -LiteralPath (Join-Path $bundleDirectory "THIRD-PARTY-NOTICES.md") -PathType Leaf) "Portable third-party notice index is missing."
Assert-True (Test-Path -LiteralPath (Join-Path $bundleDirectory "README.md") -PathType Leaf) "Portable WinPE/readme guidance is missing."
Assert-True (Test-Path -LiteralPath (Join-Path $bundleDirectory "WINPE_COMPATIBILITY.md") -PathType Leaf) "Detailed WinPE compatibility audit is missing from the package."
Assert-True (Test-Path -LiteralPath $archivePath -PathType Leaf) "Portable ZIP archive is missing."

$licensePath = Join-Path $root "LICENSE"
$licenseText = [System.IO.File]::ReadAllText($licensePath)
$licenseLines = $licenseText -split "\r?\n"
Assert-True ($licenseLines[0] -eq "MIT License" -and
    $licenseLines[1] -eq "SPDX-License-Identifier: MIT" -and
    $licenseLines[3] -eq "Copyright (c) 2026 AhBiYout" -and
    $licenseText.Contains("THE SOFTWARE IS PROVIDED ""AS IS"", WITHOUT WARRANTY OF ANY KIND") -and
    -not $licenseText.Contains("CISNet") -and
    [System.IO.File]::ReadAllText((Join-Path $bundleDirectory "LICENSE")) -ceq $licenseText) `
    "The bundled app license must be the exact MIT text with the requested copyright holder only."
$noticeText = [System.IO.File]::ReadAllText((Join-Path $bundleDirectory "THIRD-PARTY-NOTICES.md"))
Assert-True ($noticeText.Contains("GPL-3.0-or-later") -and
    $noticeText.Contains("LGPL-2.1-or-later") -and
    $noticeText.Contains("COPYING.libdivsufsort-lite.txt") -and
$noticeText.Contains("individual original notices contain the applicable terms")) `
    "The third-party notice index must distinguish component terms and preserve separate notices."
$portableBuilderText = [System.IO.File]::ReadAllText((Join-Path $root "build-v5-portable.ps1"))
$installerText = [System.IO.File]::ReadAllText((Join-Path $root "installer\WimSplitter.iss"))
$publishHelperText = [System.IO.File]::ReadAllText((Join-Path $root "push-to-github.bat"))
$publishPreflightText = [System.IO.File]::ReadAllText((Join-Path $root "push-helper-preflight.ps1"))
$ignoreText = [System.IO.File]::ReadAllText((Join-Path $root ".gitignore"))
$helperEmails = @([regex]::Matches(
    $publishHelperText,
    '(?i)[a-z0-9._+-]+@[a-z0-9.-]+\.[a-z]{2,}'
) | ForEach-Object { $_.Value })
Assert-True ($portableBuilderText.Contains('$thirdPartyNotices = Join-Path $root "THIRD-PARTY-NOTICES.md"') -and
    $portableBuilderText.Contains('Copy-Item -LiteralPath $applicationLicense -Destination $bundleDirectory') -and
    $portableBuilderText.Contains('Copy-Item -LiteralPath $thirdPartyNotices -Destination $bundleDirectory') -and
    $installerText.Contains('Source: "..\LICENSE"; DestDir: "{app}"') -and
    $installerText.Contains('Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"') -and
    $installerText.Contains("AppPublisher=AhBiYout") -and
    $installerText.Contains("VersionInfoCompany=AhBiYout") -and
    $installerText.Contains("VersionInfoCopyright=Copyright (c) 2026 AhBiYout") -and
    $installerText.Contains("VersionInfoProductName=AhBi_WimToolkit") -and
    -not $installerText.Contains("CISNet") -and
    $publishHelperText.Contains('push-helper-preflight.ps1" -Mode ValidateStaged') -and
    $publishHelperText.Contains('push-helper-preflight.ps1" -Mode StageAllowlist') -and
    $publishPreflightText.Contains('"README.md"') -and
    $publishPreflightText.Contains('"wimlib/licenses/"') -and
    $publishPreflightText.Contains("not in the publish allowlist") -and
    $publishPreflightText.Contains("sensitive filename") -and
    $publishPreflightText.Contains("No files were unstaged or reset") -and
    $publishPreflightText.Contains("build-v5-portable.ps1") -and
    $publishHelperText.Contains("EXPECTED_ORIGIN=https://github.com/AhBiYout-all/AhBi_WimToolkit.git") -and
    $publishHelperText.Contains('EXPECTED_BRANCH=main') -and
    $publishHelperText.Contains('git diff --cached --quiet') -and
    $publishHelperText.Contains('choice /c YN') -and
    $publishHelperText.Contains('git diff --cached --color=never') -and
    $publishHelperText.Contains('git diff --color=never') -and
    $publishHelperText.Contains('git status --porcelain --untracked-files=all') -and
    $publishHelperText.Contains('git fetch --no-tags origin refs/heads/main:refs/remotes/origin/main') -and
    $publishHelperText.Contains('git push origin main') -and
    $publishHelperText.Contains('git push origin "refs/tags/%RELEASE_TAG%"') -and
    $publishHelperText.Contains('Co-authored-by: Copilot App <223556219+Copilot@users.noreply.github.com>') -and
    $helperEmails.Count -eq 1 -and $helperEmails[0].EndsWith('@users.noreply.github.com') -and
    $publishHelperText -notmatch '(?im)^\s*git\s+tag\s' -and
    $publishHelperText -notmatch '(?im)^\s*git\s+push\s+.*(?:--force|-f)\b' -and
    $publishHelperText -notmatch '(?im)^\s*git\s+(?:reset|restore)\b' -and
    $publishHelperText -notmatch 'gh release create|gho_[A-Za-z0-9]{20,}|ghp_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}' -and
    $ignoreText.Contains("/push-to-github.bat") -and
    $ignoreText.Contains("/push-helper-preflight.ps1") -and
    $ignoreText -notmatch '(?im)^\s*(?:/)?(?:LICENSE|THIRD-PARTY-NOTICES\.md)\s*$') `
    "Portable/installer packaging, publish allowlist, and ignore policy must include the app and third-party notices."

$sourceFiles = @(Get-ChildItem -LiteralPath $sourceWimlib -File -Recurse | ForEach-Object {
    $_.FullName.Substring($sourceWimlib.Length).TrimStart('\')
} | Sort-Object)
$bundledFiles = @(Get-ChildItem -LiteralPath $bundleWimlib -File -Recurse | ForEach-Object {
    $_.FullName.Substring($bundleWimlib.Length).TrimStart('\')
} | Sort-Object)
Assert-True ($sourceFiles.Count -gt 0) "The source wimlib tree is empty."
Assert-True ($sourceFiles.Count -eq $bundledFiles.Count) "The bundle does not contain the complete wimlib directory."
for ($index = 0; $index -lt $sourceFiles.Count; $index++) {
    Assert-True ($sourceFiles[$index] -eq $bundledFiles[$index]) "Portable wimlib file list differs at $($sourceFiles[$index])."
}

$assembly = [System.Reflection.Assembly]::LoadFrom($appPath)
$appVersionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($appPath)
$appCompanyAttribute = [string]$assembly.GetCustomAttributes([System.Reflection.AssemblyCompanyAttribute], $false)[0].Company
$appProductAttribute = [string]$assembly.GetCustomAttributes([System.Reflection.AssemblyProductAttribute], $false)[0].Product
$appTitleAttribute = [string]$assembly.GetCustomAttributes([System.Reflection.AssemblyTitleAttribute], $false)[0].Title
$appTrademarkAttribute = [string]$assembly.GetCustomAttributes([System.Reflection.AssemblyTrademarkAttribute], $false)[0].Trademark
Assert-True ($appCompanyAttribute -eq "AhBiYout" -and
    $appVersionInfo.CompanyName -eq "AhBiYout" -and
    $appVersionInfo.LegalCopyright -eq "Copyright (c) 2026 AhBiYout" -and
    $appTrademarkAttribute -eq "AhBiYout" -and
    $appVersionInfo.LegalTrademarks -eq "AhBiYout" -and
    $appProductAttribute -eq "AhBi_WimToolkit" -and
    $appTitleAttribute -eq "AhBi_WimToolkit" -and
    $appVersionInfo.ProductName -eq $appProductAttribute -and
    $appVersionInfo.FileDescription -eq $appProductAttribute -and
    -not $appVersionInfo.CompanyName.Contains("CISNet") -and
    -not $appVersionInfo.LegalCopyright.Contains("CISNet") -and
    -not $appVersionInfo.LegalTrademarks.Contains("CISNet")) `
    "Executable version-resource owner fields must use AhBiYout and retain the current product name."
$installerPath = Join-Path $root "dist\release\AhBi_WimToolkit-Setup-v$version.exe"
if (Test-Path -LiteralPath $installerPath -PathType Leaf) {
    $installerVersionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($installerPath)
    $installerTrademarks = [string]$installerVersionInfo.LegalTrademarks
    Assert-True ($installerVersionInfo.CompanyName.Trim() -eq "AhBiYout" -and
        $installerVersionInfo.LegalCopyright.Trim() -eq "Copyright (c) 2026 AhBiYout" -and
        -not $installerTrademarks.Contains("CISNet") -and
        $installerVersionInfo.ProductName.Trim() -eq "AhBi_WimToolkit" -and
        $installerVersionInfo.FileVersion.Trim() -eq "$version.0") `
        "Installer version resources must use AhBiYout and preserve the existing product identity."
}
$mainFormType = $assembly.GetType("WimSplitterApp.MainForm", $true)
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$resolvePath = $mainFormType.GetMethod("ResolveWimlibExecutablePath", $privateStatic)
$missingFilesMethod = $mainFormType.GetMethod("GetMissingWimlibRuntimeFiles", $privateStatic)
Assert-True ($null -ne $resolvePath -and $null -ne $missingFilesMethod) "Portable wimlib resolution helpers were not found."

$x64Executable = [string]$resolvePath.Invoke($null, [object[]]@($bundleDirectory, $true))
$x86Executable = [string]$resolvePath.Invoke($null, [object[]]@($bundleDirectory, $false))
Assert-True ($x64Executable -eq (Join-Path $bundleWimlib "x64\wimlib-imagex.exe")) "64-bit process did not resolve the adjacent x64 engine."
Assert-True ($x86Executable -eq (Join-Path $bundleWimlib "x86\wimlib-imagex.exe")) "32-bit process did not resolve the adjacent x86 engine."

function Get-PeMachine {
    param([string]$Path)
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    Assert-True ($bytes.Length -gt 0x40 -and $bytes[0] -eq 0x4D -and $bytes[1] -eq 0x5A) "Not a valid PE file: $Path"
    $peOffset = [System.BitConverter]::ToInt32($bytes, 0x3C)
    Assert-True ($peOffset -ge 0 -and $peOffset + 6 -le $bytes.Length) "Invalid PE header offset: $Path"
    Assert-True ($bytes[$peOffset] -eq 0x50 -and $bytes[$peOffset + 1] -eq 0x45 -and
        $bytes[$peOffset + 2] -eq 0 -and $bytes[$peOffset + 3] -eq 0) "Invalid PE signature: $Path"
    return [System.BitConverter]::ToUInt16($bytes, $peOffset + 4)
}

foreach ($path in @(
        (Join-Path $bundleWimlib "x64\wimlib-imagex.exe"),
        (Join-Path $bundleWimlib "x64\libwim-15.dll")
    )) {
    Assert-True ((Get-PeMachine $path) -eq 0x8664) "Expected an x64 PE binary: $path"
}
foreach ($path in @(
        (Join-Path $bundleWimlib "x86\wimlib-imagex.exe"),
        (Join-Path $bundleWimlib "x86\libwim-15.dll")
    )) {
    Assert-True ((Get-PeMachine $path) -eq 0x014C) "Expected an x86 PE binary: $path"
}

$fixtureRoot = Join-Path $env:TEMP ("WimSplitter-wimlib-fixture-" + [Guid]::NewGuid().ToString("N"))
try {
    $runtimeArguments = New-Object object[] 2
    $runtimeArguments[0] = [string]$fixtureRoot
    $runtimeArguments[1] = [bool]$true
    $missingX64 = @($missingFilesMethod.Invoke($null, $runtimeArguments))
    Assert-True ($missingX64.Count -eq 2) "Missing engine and DLL must both be reported."
    $fakeEngine = [string]$resolvePath.Invoke($null, $runtimeArguments)
    [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($fakeEngine)) | Out-Null
    [System.IO.File]::WriteAllText($fakeEngine, "fixture only")
    [System.IO.File]::WriteAllText((Join-Path ([System.IO.Path]::GetDirectoryName($fakeEngine)) "libwim-15.dll"), "fixture only")
    $missingAfterStaging = @($missingFilesMethod.Invoke($null, $runtimeArguments))
    Assert-True ($missingAfterStaging.Count -eq 0) "A complete adjacent engine/DLL pair must pass runtime preflight."
} finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        [System.IO.Directory]::Delete($fixtureRoot, $true)
    }
}

$sourceText = [System.IO.File]::ReadAllText([System.IO.Path]::GetFullPath($SourcePath))
$startCapture = $sourceText.IndexOf("private void StartCapture(")
Assert-True ($startCapture -ge 0) "Capture entry point was not found."
$captureTail = $sourceText.Substring($startCapture)
$captureEnd = $captureTail.IndexOf("private void ", 1)
if ($captureEnd -ge 0) { $captureTail = $captureTail.Substring(0, $captureEnd) }
Assert-True ($captureTail.Contains("GetMissingWimlibRuntimeFiles") -and $captureTail.Contains("RunProcessSequenceAsync(wimlibExe")) "wimlib preflight or explicit engine launch is missing."
Assert-True ($captureTail.Contains("RunDismAsync(args") -and $captureTail.Contains("if (useWimlib)")) "DISM and wimlib must remain separate explicit engine branches."

$portableReadmeText = [System.IO.File]::ReadAllText((Join-Path $bundleDirectory "README.md"))
Assert-True ($portableReadmeText.Contains("WinPE-NetFx") -and $portableReadmeText.Contains("ARM64")) "WinPE architecture and GUI runtime limitations must be documented."
Assert-True ($portableReadmeText.Contains("WinPE PowerShell/WMI") -and $portableReadmeText.Contains("Get-Partition")) "WinPE inventory prerequisites must be included in the shipped portable readme."
Assert-True ($portableReadmeText.Contains("WINPE_COMPATIBILITY.md")) "The shipped portable readme must point to the detailed WinPE compatibility audit."

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    $archiveNames = @($archive.Entries | ForEach-Object { $_.FullName })
    $prefix = (Split-Path -Leaf $bundleDirectory) + "/"
    Assert-True ($archiveNames -contains ($prefix + "LICENSE")) "Portable ZIP is missing the app MIT license."
    Assert-True ($archiveNames -contains ($prefix + "THIRD-PARTY-NOTICES.md")) "Portable ZIP is missing the third-party notice index."
    Assert-True ($archiveNames -contains ($prefix + "README.md")) "Portable ZIP is missing its readme."
    Assert-True ($archiveNames -contains ($prefix + "WINPE_COMPATIBILITY.md")) "Portable ZIP is missing its detailed WinPE compatibility audit."
    Assert-True ($archiveNames -contains ($prefix + "wimlib/x64/wimlib-imagex.exe")) "Portable ZIP is missing the x64 capture engine."
    Assert-True ($archiveNames -contains ($prefix + "wimlib/x86/libwim-15.dll")) "Portable ZIP is missing the x86 runtime DLL."
    Assert-True (@($archiveNames | Where-Object { $_ -like "*/licenses/*" }).Count -gt 0) "Portable ZIP is missing license notices."
    foreach ($noticeFile in @(
            "wimlib/licenses/COPYING.txt",
            "wimlib/licenses/COPYING.GPLv3.txt",
            "wimlib/licenses/COPYING.LGPL.txt",
            "wimlib/licenses/COPYING.libdivsufsort-lite.txt"
        )) {
        Assert-True ($archiveNames -contains ($prefix + $noticeFile)) "Portable ZIP is missing original notice $noticeFile."
    }
    Assert-True ($archiveNames -contains ($prefix + "wimlib/source/wimlib-1.14.5.tar.gz")) "Portable ZIP is missing the matching upstream source."
} finally {
    $archive.Dispose()
}

Write-Output "Portable capture bundle fixtures passed for v$version."
