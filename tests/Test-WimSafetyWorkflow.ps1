param(
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.4.exe")
)

$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

$resolvedAssemblyPath = [System.IO.Path]::GetFullPath($AssemblyPath)
if (-not (Test-Path -LiteralPath $resolvedAssemblyPath -PathType Leaf)) {
    throw "Application assembly not found: $resolvedAssemblyPath"
}

$assembly = [System.Reflection.Assembly]::LoadFrom($resolvedAssemblyPath)
$mainFormType = $assembly.GetType("WimSplitterApp.MainForm", $true)
$staticFlags = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$instanceFlags = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance
$parseMethod = $mainFormType.GetMethod("ParseMountedWimInfo", $staticFlags)
$captureCollisionMethod = $mainFormType.GetMethod("IsCaptureOutputInsideSource", $staticFlags)
$directoryOverlapMethod = $mainFormType.GetMethod("AreDirectoriesOverlapping", $staticFlags)
$vhdxScriptMethod = $mainFormType.GetMethod("BuildVhdxTestScript", $staticFlags)
$createTemporaryOutputMethod = $mainFormType.GetMethod("CreateTemporaryImageOutputPath", $staticFlags)
$commitTemporaryOutputMethod = $mainFormType.GetMethod("CommitTemporaryImageOutput", $staticFlags)
$splitOutputFilesMethod = $mainFormType.GetMethod("GetSplitOutputFiles", $staticFlags)
$uniqueSplitBaseMethod = $mainFormType.GetMethod("CreateNonConflictingSplitBaseName", $staticFlags)
$uniqueBatchOutputMethod = $mainFormType.GetMethod("CreateNonConflictingBatchOutputPath", $staticFlags)
$isoCopyConflictsMethod = $mainFormType.GetMethod("GetExistingIsoCopyConflicts", $staticFlags)
$usbTargetValidationMethod = $mainFormType.GetMethod("GetUsbTargetValidationError", $staticFlags)
$isoCopyPlanMethod = $mainFormType.GetMethod("TryBuildIsoCopyPlan", $staticFlags)
$copyIsoVerifyMethod = $mainFormType.GetMethod("CopyIsoFilesWithVerification", $staticFlags)

Assert-True ($null -ne $parseMethod) "Mounted-WIM output parser was not found."
Assert-True ($null -ne $captureCollisionMethod) "Capture path collision guard was not found."
Assert-True ($null -ne $directoryOverlapMethod) "Directory overlap guard was not found."
Assert-True ($null -ne $vhdxScriptMethod) "VHDX test script builder was not found."
Assert-True ($null -ne $createTemporaryOutputMethod) "Temporary image output path builder was not found."
Assert-True ($null -ne $commitTemporaryOutputMethod) "Safe image output commit helper was not found."
Assert-True ($null -ne $splitOutputFilesMethod) "Split-output sequence detector was not found."
Assert-True ($null -ne $uniqueSplitBaseMethod) "Non-conflicting split output name helper was not found."
Assert-True ($null -ne $uniqueBatchOutputMethod) "Non-conflicting batch output path helper was not found."
Assert-True ($null -ne $isoCopyConflictsMethod) "ISO copy overwrite-conflict detector was not found."
Assert-True ($null -ne $usbTargetValidationMethod) "USB target safety validator was not found."
Assert-True ($null -ne $isoCopyPlanMethod) "ISO file-copy preflight planner was not found."
Assert-True ($null -ne $copyIsoVerifyMethod) "Verified ISO copy helper was not found."

$fixture = @"
Deployment Image Servicing and Management tool
Mounted Images:
Mount Dir : C:\WimMount\One
Image File : D:\Images\install.wim
Image Index : 3
Mounted Read/Write : Read/Write
Status : Ok

Mount Dir : C:\WimMount\Two
Image File : D:\Images\backup.wim
Image Index : 1
Mounted Read/Write : Read-only
Status : Needs Remount
"@
$records = @($parseMethod.Invoke($null, [object[]]@($fixture)))
Assert-True ($records.Count -eq 2) "Both mounted-image entries should be parsed."

$recordType = $records[0].GetType()
$mountDirField = $recordType.GetField("MountDirectory", $instanceFlags)
$imageFileField = $recordType.GetField("ImageFile", $instanceFlags)
$imageIndexField = $recordType.GetField("ImageIndex", $instanceFlags)
$readWriteField = $recordType.GetField("ReadWrite", $instanceFlags)
$statusField = $recordType.GetField("Status", $instanceFlags)
Assert-True ($mountDirField.GetValue($records[0]) -eq "C:\WimMount\One") "Mount directory was not parsed."
Assert-True ($imageFileField.GetValue($records[0]) -eq "D:\Images\install.wim") "Image path was not parsed."
Assert-True ($imageIndexField.GetValue($records[0]) -eq "3") "Image Index was not parsed."
Assert-True ($readWriteField.GetValue($records[0]) -eq "Read/Write") "Read/write state was not parsed."
Assert-True ($statusField.GetValue($records[1]) -eq "Needs Remount") "Mounted state was not parsed."

$emptyRecords = @($parseMethod.Invoke($null, [object[]]@("")))
Assert-True ($emptyRecords.Count -eq 0) "Empty DISM output should produce no records."
$koreanMountLabel = [string]::Concat([char]0xB9C8, [char]0xC6B4, [char]0xD2B8, " ",
    [char]0xB514, [char]0xB809, [char]0xD130, [char]0xB9AC)
$koreanFixture = "$koreanMountLabel : C:\WimMount\korean`r`nImage File : D:\Images\install.wim`r`nImage Index : 2`r`nMounted Read/Write : Read-only`r`nStatus : Ok"
$koreanRecords = @($parseMethod.Invoke($null, [object[]]@($koreanFixture)))
Assert-True ($koreanRecords.Count -eq 1) "Korean DISM field labels should be parsed."
Assert-True ($mountDirField.GetValue($koreanRecords[0]) -eq "C:\WimMount\korean") "Korean mount-directory field was not parsed."

$root = [System.IO.Path]::Combine([System.IO.Path]::GetTempPath(), "WimSplitter-SafetyFixture")
$nested = [System.IO.Path]::Combine($root, "nested")
$sibling = [System.IO.Path]::Combine([System.IO.Path]::GetTempPath(), "WimSplitter-SafetySibling")
$inside = $captureCollisionMethod.Invoke($null, [object[]]@($root, [System.IO.Path]::Combine($nested, "capture.wim")))
$outside = $captureCollisionMethod.Invoke($null, [object[]]@($root, [System.IO.Path]::Combine($sibling, "capture.wim")))
$overlap = $directoryOverlapMethod.Invoke($null, [object[]]@($root, $nested))
$separate = $directoryOverlapMethod.Invoke($null, [object[]]@($root, $sibling))
Assert-True $inside "An output nested below the capture source must be rejected."
Assert-True (-not $outside) "A sibling output directory must not be treated as nested."
Assert-True $overlap "Nested directories must be recognized as overlapping."
Assert-True (-not $separate) "Separate sibling directories must not overlap."

$outputFixtureDir = Join-Path ([System.IO.Path]::GetTempPath()) ("WimSplitter-output-fixture-" + [guid]::NewGuid().ToString("N"))
[System.IO.Directory]::CreateDirectory($outputFixtureDir) | Out-Null
try {
    $finalPath = Join-Path $outputFixtureDir "image.wim"
    [System.IO.File]::WriteAllText($finalPath, "original-image")
    $originalInfo = Get-Item -LiteralPath $finalPath
    $tempOutput = [string]$createTemporaryOutputMethod.Invoke($null, [object[]]@([string]$finalPath))
    Assert-True ([System.IO.Path]::GetDirectoryName($tempOutput) -eq $outputFixtureDir) "Temporary image output must be beside the final destination."
    Assert-True ([System.IO.Path]::GetExtension($tempOutput) -eq ".wim") "Temporary image output must retain the target image extension."
    [System.IO.File]::WriteAllText($tempOutput, "replacement-image")
    $commitTemporaryOutputMethod.Invoke($null, [object[]]@([string]$tempOutput, [string]$finalPath, [bool]$true,
        [long]$originalInfo.Length, [datetime]$originalInfo.LastWriteTimeUtc))
    Assert-True ([System.IO.File]::ReadAllText($finalPath) -eq "replacement-image") "A successful staged output should atomically replace the old image."
    Assert-True (-not [System.IO.File]::Exists($tempOutput)) "A committed temporary output should no longer remain."

    $staleOutput = Join-Path $outputFixtureDir "stale.wim"
    [System.IO.File]::WriteAllText($staleOutput, "original")
    $staleInfo = Get-Item -LiteralPath $staleOutput
    $staleLength = [long]$staleInfo.Length
    $staleLastWriteUtc = [datetime]$staleInfo.LastWriteTimeUtc
    $staleTemp = [string]$createTemporaryOutputMethod.Invoke($null, [object[]]@([string]$staleOutput))
    [System.IO.File]::WriteAllText($staleTemp, "replacement")
    [System.IO.File]::WriteAllText($staleOutput, "concurrent-change")
    $commitFailed = $false
    try {
        $commitTemporaryOutputMethod.Invoke($null, [object[]]@([string]$staleTemp, [string]$staleOutput, [bool]$true,
            $staleLength, $staleLastWriteUtc))
    } catch {
        $commitFailed = $true
    }
    Assert-True $commitFailed "A target changed during processing must not be overwritten."
    Assert-True ([System.IO.File]::ReadAllText($staleOutput) -eq "concurrent-change") "The newer concurrent target must remain intact."

    [System.IO.File]::WriteAllText((Join-Path $outputFixtureDir "install.swm"), "one")
    [System.IO.File]::WriteAllText((Join-Path $outputFixtureDir "install2.swm"), "two")
    [System.IO.File]::WriteAllText((Join-Path $outputFixtureDir "install_extra.swm"), "unrelated")
    [System.IO.File]::WriteAllText((Join-Path $outputFixtureDir "installer.swm"), "unrelated")
    $splitFiles = @($splitOutputFilesMethod.Invoke($null, [object[]]@([string]$outputFixtureDir, [string]"install")))
    Assert-True ($splitFiles.Count -eq 2) "Split sequence detection must exclude unrelated prefix-matching SWM files."
    $newBase = [string]$uniqueSplitBaseMethod.Invoke($null, [object[]]@([string]$outputFixtureDir, [string]"install"))
    Assert-True ($newBase -ne "install" -and @($splitOutputFilesMethod.Invoke($null, [object[]]@([string]$outputFixtureDir, [string]$newBase))).Count -eq 0) "A new split set must use a non-conflicting name."
    $batchPath = [string]$uniqueBatchOutputMethod.Invoke($null, [object[]]@([string]$outputFixtureDir, [string]"image_batch", [string]".wim"))
    Assert-True (-not [System.IO.File]::Exists($batchPath) -and [System.IO.Path]::GetExtension($batchPath) -eq ".wim") "Batch output must be uniquely named and retain its WIM extension."
    [System.IO.File]::WriteAllText((Join-Path $outputFixtureDir "checksum-only.checksum.sha256"), "preserve")
    $checksumSafeBase = [string]$uniqueSplitBaseMethod.Invoke($null, [object[]]@([string]$outputFixtureDir, [string]"checksum-only"))
    Assert-True ($checksumSafeBase -ne "checksum-only") "A pre-existing checksum file must reserve its split base name."

    $isoRoot = Join-Path $outputFixtureDir "iso"
    $usbRoot = Join-Path $outputFixtureDir "usb"
    [System.IO.Directory]::CreateDirectory((Join-Path $isoRoot "sources")) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $usbRoot "sources")) | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $isoRoot "sources\setup.bin"), "setup")
    [System.IO.File]::WriteAllText((Join-Path $isoRoot "sources\install.wim"), "image")
    [System.IO.File]::WriteAllText((Join-Path $usbRoot "sources\setup.bin"), "old setup")
    [System.IO.File]::WriteAllText((Join-Path $usbRoot "sources\install.wim"), "old image")
    $bootCopyConflicts = @($isoCopyConflictsMethod.Invoke($null,
        [object[]]@([string]$isoRoot, [string]$usbRoot, [bool]$true)))
    $allCopyConflicts = @($isoCopyConflictsMethod.Invoke($null,
        [object[]]@([string]$isoRoot, [string]$usbRoot, [bool]$false)))
    Assert-True ($bootCopyConflicts.Count -eq 1 -and $allCopyConflicts.Count -eq 2) "Copy conflict detection must account for the install-image exclusion mode."

    $fixedTargetError = [string]$usbTargetValidationMethod.Invoke($null,
        [object[]]@([System.IO.DriveType]::Fixed, [bool]$true, [string]"NTFS", [string]"C:\", [string]"D:\"))
    $networkTargetError = [string]$usbTargetValidationMethod.Invoke($null,
        [object[]]@([System.IO.DriveType]::Network, [bool]$true, [string]"NTFS", [string]"Z:\", [string]"C:\"))
    $exfatTargetError = [string]$usbTargetValidationMethod.Invoke($null,
        [object[]]@([System.IO.DriveType]::Removable, [bool]$true, [string]"exFAT", [string]"E:\", [string]"C:\"))
    $windowsTargetError = [string]$usbTargetValidationMethod.Invoke($null,
        [object[]]@([System.IO.DriveType]::Removable, [bool]$true, [string]"FAT32", [string]"C:\", [string]"C:\"))
    Assert-True ($fixedTargetError -match "fixed/internal") "Fixed/internal targets must be rejected."
    Assert-True ($networkTargetError -match "not a removable") "Network targets must be rejected."
    Assert-True ($exfatTargetError -match "Unsupported USB filesystem") "Unsupported filesystems must be rejected."
    Assert-True ($windowsTargetError -match "running Windows") "The running Windows volume must be rejected even if presented as removable."

    $verifiedIsoRoot = Join-Path $outputFixtureDir "verified-iso"
    $verifiedUsbRoot = Join-Path $outputFixtureDir "verified-usb"
    [System.IO.Directory]::CreateDirectory((Join-Path $verifiedIsoRoot "sources")) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $verifiedIsoRoot "boot")) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $verifiedIsoRoot "efi\boot")) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $verifiedUsbRoot "sources")) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $verifiedUsbRoot "efi\boot")) | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $verifiedIsoRoot "setup.exe"), "setup-fixture")
    [System.IO.File]::WriteAllText((Join-Path $verifiedIsoRoot "sources\boot.wim"), "boot-fixture")
    [System.IO.File]::WriteAllText((Join-Path $verifiedIsoRoot "sources\install.wim"), "large-image-excluded")
    [System.IO.File]::WriteAllText((Join-Path $verifiedIsoRoot "bootmgr"), "bios-boot-fixture")
    [System.IO.File]::WriteAllText((Join-Path $verifiedIsoRoot "efi\boot\bootx64.efi"), "uefi-boot-fixture")
    [System.IO.File]::WriteAllText((Join-Path $verifiedUsbRoot "setup.exe"), "old-setup")
    [System.IO.File]::WriteAllText((Join-Path $verifiedUsbRoot "keep.txt"), "unrelated-file")
    $planArgs = [object[]]@([string]$verifiedIsoRoot, [bool]$true, $null, [long]0, $null)
    $planValid = [bool]$isoCopyPlanMethod.Invoke($null, $planArgs)
    $plannedFiles = @($planArgs[2])
    Assert-True $planValid "A fixture ISO with required setup, image, BIOS, and UEFI files should pass preflight."
    Assert-True ($plannedFiles.Count -eq 4 -and [long]$planArgs[3] -gt 0) "The ISO copy plan should exclude install.wim and size all remaining files."
    $copyResult = $copyIsoVerifyMethod.Invoke($null, [object[]]@([string]$verifiedIsoRoot, [string]$verifiedUsbRoot, [bool]$true))
    $copyResultType = $copyResult.GetType()
    $copyErrorField = $copyResultType.GetField("Error", $instanceFlags)
    $filesBeforeField = $copyResultType.GetField("FilesBefore", $instanceFlags)
    $filesCopiedField = $copyResultType.GetField("FilesCopied", $instanceFlags)
    $filesAfterField = $copyResultType.GetField("FilesAfter", $instanceFlags)
    $filesVerifiedField = $copyResultType.GetField("FilesHashVerified", $instanceFlags)
    Assert-True ([string]::IsNullOrEmpty([string]$copyErrorField.GetValue($copyResult))) "The fixture ISO copy and required-file checks should pass."
    Assert-True ([int]$filesBeforeField.GetValue($copyResult) -eq 2 -and [int]$filesCopiedField.GetValue($copyResult) -eq 4) "The USB copy result should report pre-copy and copied file counts."
    Assert-True ([int]$filesAfterField.GetValue($copyResult) -eq 5 -and [int]$filesVerifiedField.GetValue($copyResult) -eq 4) "Post-copy count and every copied file's SHA-256 should be verified."
    Assert-True ([System.IO.File]::ReadAllText((Join-Path $verifiedUsbRoot "keep.txt")) -eq "unrelated-file") "Unrelated target USB files must be preserved."
    Assert-True (-not [System.IO.File]::Exists((Join-Path $verifiedUsbRoot "sources\install.wim"))) "The ISO copy stage must continue excluding install.wim."
    Assert-True ([System.IO.File]::ReadAllText((Join-Path $verifiedUsbRoot "setup.exe")) -eq "setup-fixture") "Only the explicitly planned same-path file should be overwritten."

    [System.IO.File]::Delete((Join-Path $verifiedIsoRoot "efi\boot\bootx64.efi"))
    $missingBootPlanArgs = [object[]]@([string]$verifiedIsoRoot, [bool]$true, $null, [long]0, $null)
    $missingBootPlanValid = [bool]$isoCopyPlanMethod.Invoke($null, $missingBootPlanArgs)
    Assert-True (-not $missingBootPlanValid -and [string]$missingBootPlanArgs[4] -match "boot loader") "An ISO without an EFI boot loader must fail preflight."

    $sourcePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"))
    $source = [System.IO.File]::ReadAllText($sourcePath)
    foreach ($unsafeDeletion in @("File.Delete(outPath)", "File.Delete(optPath)", "File.Delete(outWimPath)", 'File.Delete(dst)')) {
        Assert-True (-not $source.Contains($unsafeDeletion)) "Existing output must not be deleted before its replacement is complete: $unsafeDeletion"
    }
    Assert-True ($source.Contains("CommitTemporaryImageOutput(tempOutputPath, outWimPath") -and
        $source.Contains("CommitTemporaryImageOutput(tempOutputPath, outPath") -and
        $source.Contains("CommitTemporaryImageOutput(tempOptPath, optPath")) "Export operations must promote staged outputs only after DISM succeeds."
    Assert-True ($source.Contains('BeginTrackedOperation("merge"')) "SWM merge must be included in persisted task tracking."
    Assert-True ($source.Contains("CopyUsbIsoFilesAndVerify(isoRoot, usbRoot, true)") -and
        $source.Contains("ConfirmUsbTargetPreflight(usbRoot, requiredBytes")) "Both USB ISO workflows must recheck the target and use the verified copy path."
} finally {
    if ([System.IO.Directory]::Exists($outputFixtureDir)) {
        [System.IO.Directory]::Delete($outputFixtureDir, $true)
    }
}

$vhdxScript = $vhdxScriptMethod.Invoke($null, [object[]]@("C:\WimSplitter-Test.vhdx", 8))
foreach ($requiredText in @(
    "New-VHD -Path",
    "-Dynamic -SizeBytes",
    "Get-Disk -Number `$image.Number",
    "IsBoot -or `$disk.IsSystem",
    "File Backed Virtual",
    "PartitionStyle -ne 'RAW'",
    "Initialize-Disk -Number `$disk.Number -PartitionStyle GPT",
    "Format-Volume -Partition `$partition -FileSystem NTFS",
    "[IO.File]::WriteAllText(`$marker",
    "Dismount-VHD -Path `$path",
    "refusing to overwrite",
    "file was preserved"
)) {
    Assert-True ($vhdxScript.Contains($requiredText)) "Generated VHDX script is missing required safety behavior: $requiredText"
}
Assert-True (-not $vhdxScript.Contains("Remove-Item")) "The VHDX script must never delete created files."
$quotedPathScript = $vhdxScriptMethod.Invoke($null, [object[]]@("C:\WimSplitter\it's.vhdx", 4))
Assert-True ($quotedPathScript.Contains("`$path = 'C:\WimSplitter\it''s.vhdx'")) "PowerShell single-quote escaping must preserve user paths."

$tokens = $null
$parseErrors = $null
[System.Management.Automation.Language.Parser]::ParseInput($vhdxScript, [ref]$tokens, [ref]$parseErrors) | Out-Null
Assert-True ($parseErrors.Count -eq 0) ("Generated VHDX PowerShell did not parse: " + (($parseErrors | ForEach-Object { $_.Message }) -join "; "))

Write-Output "WIM safety workflow fixture tests passed."
