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
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$privateInstance = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$partitionType = $mainFormType.GetNestedType("DiskPartitionInfo", [System.Reflection.BindingFlags]::NonPublic)
$parseMethod = $mainFormType.GetMethod("ParseDiskPartitionOutput", $privateStatic)
$sameSnapshotMethod = $mainFormType.GetMethod("AreSamePartitionSnapshot", $privateStatic)
$rootMethod = $mainFormType.GetMethod("GetApplyPartitionRoot", $privateStatic)
$defaultMethod = $mainFormType.GetMethod("FindDefaultApplyPartition", $privateStatic)
$rootTargetMethod = $mainFormType.GetMethod("IsApplyTargetVolumeRoot", $privateStatic)
$currentVolumeMethod = $mainFormType.GetMethod("IsCurrentWindowsVolumeTarget", $privateStatic)
$findQueuedBootMethod = $mainFormType.GetMethod("FindQueuedBootPartition", $privateStatic)
$formatValidationMethod = $mainFormType.GetMethod("GetApplyFormatTargetValidationError", $privateStatic)
$formatScriptMethod = $mainFormType.GetMethod("BuildApplyFormatScript", $privateStatic)
$imageIndexType = $mainFormType.GetNestedType("WimImageIndexInfo", [System.Reflection.BindingFlags]::NonPublic)
$createReturnStateMethod = $mainFormType.GetMethod("CreateApplyReturnState", $privateStatic)
$sourceUnchangedMethod = $mainFormType.GetMethod("IsApplyReturnSourceUnchanged", $privateStatic)
$restorableIndexMethod = $mainFormType.GetMethod("FindRestorableApplyReturnIndex", $privateStatic)
$handoffGuardMethod = $mainFormType.GetMethod("CanStartPartitionInitializationHandoff", $privateStatic)

Assert-True ($null -ne $partitionType -and $null -ne $parseMethod) "Partition fixture parser was not found."
Assert-True ($null -ne $sameSnapshotMethod -and $null -ne $rootMethod -and $null -ne $defaultMethod) "Partition safety helpers were not found."
Assert-True ($null -ne $rootTargetMethod -and $null -ne $currentVolumeMethod -and $null -ne $findQueuedBootMethod) "Partition path/boot queue helpers were not found."
Assert-True ($null -ne $formatValidationMethod -and $null -ne $formatScriptMethod) "Windows-target format safety helpers were not found."
Assert-True ($null -ne $imageIndexType -and $null -ne $createReturnStateMethod -and
    $null -ne $sourceUnchangedMethod -and $null -ne $restorableIndexMethod -and $null -ne $handoffGuardMethod) `
    "Close-return state and re-entry guards were not found."

$guid = "c12a7328-f81f-11d2-ba4b-00a0c93ec93b"
$basicGuid = "ebd0a0a2-b9e5-4433-87c0-68b6b72699c7"
$label = [Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes("Windows Target"))
$rows = @(
    "0|1|C||0|0|10737418240|NTFS|GPT|1|C:\|",
    "2|1|X||0|0|10737418240|NTFS|GPT|1|X:\|",
    "1|1||$guid|0|0|268435456|FAT32|GPT|0|\\?\Volume{11111111-2222-3333-4444-555555555555}\|",
    "1|3|W|$basicGuid|0|0|21474836480|NTFS|GPT|0|W:\|$label",
    "1|4|F||0|0|4294967296|FAT32|GPT|0|F:\|"
) -join "`r`n"
$partitions = $parseMethod.Invoke($null, [object[]]@($rows))
Assert-True ($partitions.Count -eq 5) "All local partition rows should be parsed, including a drive-letter-free EFI partition."

$windowsTarget = $partitions[3]
$volumeLabelField = $partitionType.GetField("VolumeLabel", $privateInstance)
$driveLetterField = $partitionType.GetField("DriveLetter", $privateInstance)
$partitionNumberField = $partitionType.GetField("PartitionNumber", $privateInstance)
Assert-True ($volumeLabelField.GetValue($windowsTarget) -eq "Windows Target") "UTF-8/base64 volume labels should round-trip."
Assert-True ($driveLetterField.GetValue($windowsTarget) -eq "W") "Drive letters should be normalized."
Assert-True ($rootMethod.Invoke($null, [object[]]@($windowsTarget)) -eq "W:\") "ApplyDir should default to the selected volume root."
Assert-True ([bool]$rootTargetMethod.Invoke($null, [object[]]@("W:\", $windowsTarget))) "A partition root should be classified as standard."
Assert-True (-not [bool]$rootTargetMethod.Invoke($null, [object[]]@("W:\Windows", $windowsTarget))) "A subdirectory must be classified as nonstandard."
Assert-True ([bool]$currentVolumeMethod.Invoke($null, [object[]]@("C:\", "C:\Windows"))) "The running Windows volume should be identified."
Assert-True (-not [bool]$currentVolumeMethod.Invoke($null, [object[]]@("W:\", "C:\Windows"))) "A different volume should not be identified as the running Windows volume."

$defaultPartition = $defaultMethod.Invoke($null, [object[]]@($partitions, "C:\Windows"))
Assert-True ($driveLetterField.GetValue($defaultPartition) -eq "W") "The default target should prefer non-system NTFS and exclude the running Windows volume."
$efiOnly = $parseMethod.Invoke($null, [object[]]@("1|1|Z|$guid|0|0|1073741824|NTFS|GPT|0|Z:\|"))
Assert-True ($null -eq $defaultMethod.Invoke($null, [object[]]@($efiOnly, "C:\Windows"))) "An EFI System Partition must never be selected as the default Windows image target."

$changedLabel = [Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes("Changed Label"))
$snapshotChanged = $parseMethod.Invoke($null, [object[]]@($rows.Replace($label, $changedLabel)))
Assert-True (-not [bool]$sameSnapshotMethod.Invoke($null, [object[]]@($windowsTarget, $snapshotChanged[3]))) "A changed volume label should invalidate a previously loaded snapshot."
$driveLetterField.SetValue($snapshotChanged[3], "Y")
Assert-True (-not [bool]$sameSnapshotMethod.Invoke($null, [object[]]@($windowsTarget, $snapshotChanged[3]))) "A changed drive letter should invalidate a previously loaded snapshot."

$queuedEfi = $findQueuedBootMethod.Invoke($null, [object[]]@($partitions, "partition:1:1"))
Assert-True ($null -ne $queuedEfi -and $partitionNumberField.GetValue($queuedEfi) -eq 1) "Queued stable disk/partition identity should restore a drive-letter-free EFI target."
$queuedLegacy = $findQueuedBootMethod.Invoke($null, [object[]]@($partitions, "C:"))
Assert-True ($null -ne $queuedLegacy -and $driveLetterField.GetValue($queuedLegacy) -eq "C") "Legacy queued drive-letter targets should remain readable."
Assert-True ($null -eq $findQueuedBootMethod.Invoke($null, [object[]]@($partitions, "partition:99:99"))) "A missing queued boot target must not fall back silently."

$formatError = $formatValidationMethod.Invoke($null, [object[]]@($windowsTarget, $partitions[2], "W:\", "C:\Windows"))
Assert-True ($null -eq $formatError) "A verified NTFS GPT Basic Data volume distinct from the separate EFI target may be explicitly formatted."
$sameAsBootError = $formatValidationMethod.Invoke($null, [object[]]@($windowsTarget, $windowsTarget, "W:\", "C:\Windows"))
Assert-True ($sameAsBootError -eq "boot-target") "The same partition must never be treated as both Windows and boot target for formatting."
$efiError = $formatValidationMethod.Invoke($null, [object[]]@($efiOnly[0], $null, "Z:\", "C:\Windows"))
Assert-True ($efiError -eq "efi-system-partition") "EFI System Partitions must be rejected as format targets."
$activeMbr = $parseMethod.Invoke($null, [object[]]@("3|1|A||7|1|10737418240|NTFS|MBR|0|A:\|"))[0]
$activeMbrError = $formatValidationMethod.Invoke($null, [object[]]@($activeMbr, $null, "A:\", "C:\Windows"))
Assert-True ($activeMbrError -eq "active-mbr-partition") "An active MBR boot partition must be rejected as a format target."
$systemDisk = $parseMethod.Invoke($null, [object[]]@("2|1|S|$basicGuid|0|0|10737418240|NTFS|GPT|1|S:\|"))[0]
$systemDiskError = $formatValidationMethod.Invoke($null, [object[]]@($systemDisk, $null, "S:\", "C:\Windows"))
Assert-True ($systemDiskError -eq "system-boot-disk") "Formatting on a system/boot disk must be blocked."
$unknownPartition = $parseMethod.Invoke($null, [object[]]@("2|2|U|de94bba4-06d1-4d40-a16a-bfd50179d6ac|0|0|10737418240|NTFS|GPT|0|U:\|"))[0]
$unknownPartitionError = $formatValidationMethod.Invoke($null, [object[]]@($unknownPartition, $null, "U:\", "C:\Windows"))
Assert-True ($unknownPartitionError -eq "not-basic-data-partition") "Recovery or unknown GPT partition types must fail closed."
$subdirectoryError = $formatValidationMethod.Invoke($null, [object[]]@($windowsTarget, $null, "W:\Windows", "C:\Windows"))
Assert-True ($subdirectoryError -eq "not-volume-root") "Formatting must require the selected volume root, not a subdirectory."
$runningWindows = $parseMethod.Invoke($null, [object[]]@("3|1|C|$basicGuid|0|0|10737418240|NTFS|GPT|0|C:\|"))[0]
$runningWindowsError = $formatValidationMethod.Invoke($null, [object[]]@($runningWindows, $null, "C:\", "C:\Windows"))
Assert-True ($runningWindowsError -eq "running-windows-volume") "The running Windows volume must never be formatted."
$unsupportedFileSystem = $parseMethod.Invoke($null, [object[]]@("3|2|R|$basicGuid|0|0|10737418240|ReFS|GPT|0|R:\|"))[0]
$unsupportedFileSystemError = $formatValidationMethod.Invoke($null, [object[]]@($unsupportedFileSystem, $null, "R:\", "C:\Windows"))
Assert-True ($unsupportedFileSystemError -eq "unsupported-filesystem") "Unknown or unsupported current file systems must be blocked."

$tempSource = [System.IO.Path]::GetTempFileName()
try {
    [System.IO.File]::WriteAllBytes($tempSource, [byte[]](1, 2, 3, 4))
    $returnImage = [System.Activator]::CreateInstance($imageIndexType)
    $imageIndexType.GetField("Index", $privateInstance).SetValue($returnImage, 2)
    $imageIndexType.GetField("Name", $privateInstance).SetValue($returnImage, "Windows fixture")
    $sourceMetadata = Get-Item -LiteralPath $tempSource
    $returnState = $createReturnStateMethod.Invoke($null, [object[]]@(
        $tempSource, $tempSource, [long]$sourceMetadata.Length, $sourceMetadata.LastWriteTimeUtc, $true, $returnImage))
    Assert-True ($null -ne $returnState) "A currently selected Index for an existing source should produce a minimal return snapshot."
    Assert-True ($null -eq $createReturnStateMethod.Invoke($null, [object[]]@(
        $tempSource, $tempSource, ([long]$sourceMetadata.Length + 1), $sourceMetadata.LastWriteTimeUtc, $true, $returnImage))) `
        "A source changed after its index query must not be captured as a valid return snapshot."
    $returnFields = @($returnState.GetType().GetFields($privateInstance) | ForEach-Object { $_.Name } | Sort-Object)
    Assert-True (($returnFields -join ",") -eq "ImageIndex,SourceLastWriteUtc,SourceLength,SourcePath") `
        "Return state must not retain target paths, partition snapshots, or format confirmation."
    Assert-True ([bool]$sourceUnchangedMethod.Invoke($null, [object[]]@($returnState, $tempSource))) `
        "An unchanged source path, size, and timestamp should remain eligible for Index restoration."
    $imageListType = [System.Collections.Generic.List``1].MakeGenericType(@($imageIndexType))
    $validIndexes = [System.Activator]::CreateInstance($imageListType)
    $null = $validIndexes.Add($returnImage)
    Assert-True ([int]$restorableIndexMethod.Invoke($null, [object[]]@($returnState, $tempSource, $validIndexes)) -eq 2) `
        "A return Index should restore only when the freshly queried list contains that exact Index."
    $missingIndexes = [System.Activator]::CreateInstance($imageListType)
    $missingImage = [System.Activator]::CreateInstance($imageIndexType)
    $imageIndexType.GetField("Index", $privateInstance).SetValue($missingImage, 3)
    $null = $missingIndexes.Add($missingImage)
    Assert-True ([int]$restorableIndexMethod.Invoke($null, [object[]]@($returnState, $tempSource, $missingIndexes)) -eq -1) `
        "A missing Index must not be silently selected."
    [System.IO.File]::AppendAllText($tempSource, "changed")
    Assert-True (-not [bool]$sourceUnchangedMethod.Invoke($null, [object[]]@($returnState, $tempSource))) `
        "A source changed during the handoff must invalidate the preserved Index."
    Assert-True ([int]$restorableIndexMethod.Invoke($null, [object[]]@($returnState, $tempSource, $validIndexes)) -eq -1) `
        "A changed source must not restore an Index even when its number is present."
} finally {
    Remove-Item -LiteralPath $tempSource -Force -ErrorAction SilentlyContinue
}
Assert-True ([bool]$handoffGuardMethod.Invoke($null, [object[]]@($false, $false)) -and
    -not [bool]$handoffGuardMethod.Invoke($null, [object[]]@($true, $false)) -and
    -not [bool]$handoffGuardMethod.Invoke($null, [object[]]@($false, $true))) `
    "A close-return handoff must run once and must not run after the dialog is disposed."

$formatScript = [string]$formatScriptMethod.Invoke($null, [object[]]@($windowsTarget))
Assert-True ($formatScript.Contains('Get-Disk -Number $diskNumber') -and
    $formatScript.Contains('Get-Partition -DiskNumber $diskNumber -PartitionNumber $partitionNumber')) "The format command must target the exact selected disk and partition."
Assert-True ($formatScript.Contains('Format-Volume -Partition $partition -FileSystem NTFS') -and
    $formatScript.Contains("Post-format verification did not confirm NTFS")) "Only the selected Windows volume should be formatted as NTFS and verified."
Assert-True ($formatScript.Contains("Target disk is offline, read-only, system, or boot disk") -and
    $formatScript.Contains("Selected partition is not an eligible Windows data partition")) "The final format process must repeat critical disk and partition-role guards."
Assert-True (-not $formatScript.Contains("Format-Volume -DriveLetter") -and -not $formatScript.Contains("bootPartition")) "The format process must not target a drive letter generically or format the separate boot target."

$badOutputRejected = $false
try {
    $parseMethod.Invoke($null, [object[]]@("1|3|W|NTFS"))
} catch {
    $badOutputRejected = $true
}
Assert-True $badOutputRejected "Malformed/incomplete inventory must fail closed."

$sourcePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"))
$source = [System.IO.File]::ReadAllText($sourcePath, (New-Object System.Text.UTF8Encoding($false, $true)))
$uiStart = $source.IndexOf("private void BtnApplyImg_Click", [System.StringComparison]::Ordinal)
$uiEnd = $source.IndexOf("private List<DiskPartitionInfo> GetDiskPartitions", $uiStart, [System.StringComparison]::Ordinal)
Assert-True ($uiStart -ge 0 -and $uiEnd -gt $uiStart) "Apply dialog method boundaries were not found."
$ui = $source.Substring($uiStart, $uiEnd - $uiStart)
Assert-True ($ui.Contains("ComboBox cmbApplyPartition") -and $ui.Contains("ComboBox cmbBootPartition") -and
    $ui.Contains("Windows target:") -and $ui.Contains("Boot target (separate):")) "The Windows and boot targets must use distinct partition lists."
Assert-True ($ui.Contains("ReadOnly = true") -and $ui.Contains("bReloadPartitions") -and $ui.Contains("beginPartitionLoad();")) "ApplyDir must be explicit/read-only and inventory reload must be available."
Assert-True ([regex]::IsMatch($ui, "cmbApplyPartition\.Enabled\s*=\s*true;\s*partitionSelectionReady\s*=\s*true;")) "A successful inventory load must re-enable the Windows-target selector."
Assert-True ($ui.Contains("applyForm.Resize +=") -and $ui.Contains("DropDownWidth = dropDownWidth")) "Partition-list dropdown widths must adapt when the window is resized."
Assert-True ($ui.Contains("DrawMode = DrawMode.OwnerDrawFixed") -and $ui.Contains("DrawPartitionListItem(e2, applyPartitionOptions, false, cmbBootMode.SelectedIndex)") -and
    $ui.Contains("DrawPartitionListItem(e2, bootPartitionOptions, true, cmbBootMode.SelectedIndex)") -and
    $ui.Contains("bool compatibleBootRole = !bootList")) "Both lists must use role-aware drawing and gray out boot-mode-incompatible choices."
Assert-True ($ui.Contains("Color.FromArgb(35, 67, 94)") -and $ui.Contains("Color.FromArgb(91, 62, 35)") -and
    $ui.Contains("Color.FromArgb(232, 234, 237)")) "ESP, BIOS/MBR Active, and general partitions must use distinct dark-theme colors."
$koreanBlueLegend = [string]::Concat([char]0xD30C, [char]0xB791, ": UEFI ESP")
$koreanOrangeLegend = [string]::Concat([char]0xC8FC, [char]0xD669, ": BIOS/MBR Active")
Assert-True ($ui.Contains("Blue: UEFI ESP") -and $ui.Contains("Orange: BIOS/MBR Active") -and
    $ui.Contains($koreanBlueLegend) -and $ui.Contains($koreanOrangeLegend)) "A bilingual color legend must clarify the role colors."
Assert-True ($ui.Contains("System partition list is unavailable. Reload it") -and $ui.Contains("Color.FromArgb(253, 231, 230)") -and
    $ui.Contains("Color.FromArgb(255, 242, 214)")) "Empty/query-failed inventory must remain visibly warned in both themes."
Assert-True ([regex]::IsMatch($ui, "lblPartitionLegend\s*=\s*new Label\s*\{\s*Location\s*=\s*new Point\(140,\s*176\),\s*Size\s*=\s*new Size\(681,\s*28\)") -and
    [regex]::IsMatch($ui, "lblBootTargetSummary\s*=\s*new Label\s*\{\s*Location\s*=\s*new Point\(140,\s*208\),\s*Size\s*=\s*new Size\(681,\s*40\)") -and
    $ui.Contains("applyOptions.AutoScrollMinSize = new Size(1, 720)") -and
    $ui.Contains("reflowApplyBootLayout();")) "The legend/status rows must not overlap and all shifted controls must remain reachable by scrolling."
Assert-True ($ui.Contains("AutoEllipsis = false") -and
    $ui.Contains("lBootNotice.Height = Math.Max(42") -and
    $ui.Contains("lblBootTargetSummary.Height = Math.Max(40") -and
    $ui.Contains("lblPartitionLegend.Height = Math.Max(28")) "Boot-target legend, summary, and notice text must wrap and expand instead of clipping."
Assert-True ($ui.Contains("cmbBootPartition.ItemHeight = 28") -and
    $ui.Contains("cmbBootPartition.Size = new Size(cmbBootPartition.Width, 28)") -and
    $ui.Contains("lBootNotice.Top = cmbBootMode.Bottom + 8") -and
    $ui.Contains("bDiskPrep.Top = lBootNotice.Bottom + 6") -and
    $ui.Contains("int desiredImageTop = bDiskPrep.Bottom + 12")) "Owner-drawn boot-target height and every following row must be reflowed without overlap."
Assert-True ($ui.Contains("BuildApplyTargetConfirmation") -and $ui.Contains("Not mapped to a local partition; apply will be blocked")) "Custom/non-local target paths must be explained and safely blocked."
Assert-True ($ui.Contains("FindPartitionForPath(partitions, applyDir)") -and $ui.Contains("osPartition.DiskNumber != refreshedSelection.DiskNumber") -and
    $ui.Contains("sourceImagePath, applyDir, true, 0")) "Apply must re-map the actual path, require the selected partition, and retain the NTFS preflight."
Assert-True ($ui.Contains("AreSamePartitionSnapshot(selectedBootPartition, refreshedBoot)") -and $ui.Contains("ResolveBootPartition(partitions, osPartition")) "Boot targets must be refreshed and pass the existing firmware compatibility checks."
Assert-True ([regex]::IsMatch($ui, "cFormatApplyTarget\s*=\s*new CheckBox\s*\{[^}]*Checked\s*=\s*false") -and
    $ui.Contains("Format the selected Windows target before apply (ERASE ALL DATA)") -and
    $ui.Contains("Select file system...") -and $ui.Contains('cmbApplyFormatFileSystem.Items.Add("NTFS")')) "Formatting must be opt-in and require an explicit NTFS selection."
Assert-True ($ui.Contains("BuildApplyFormatConfirmation") -and
    $source.Contains("All existing files and data on this selected Windows target partition will be permanently erased") -and
    $source.Contains("Separate boot target (not formatted)")) "The final confirmation must name the exact target, warn about data loss, and keep the boot target separate."
Assert-True ($ui.Contains("MessageBoxButtons.YesNo") -and $ui.Contains("!= DialogResult.Yes) return;") -and
    $ui.IndexOf("BuildApplyFormatConfirmation", [StringComparison]::Ordinal) -lt $ui.IndexOf("RunApplyFormatAsync(formatScript", [StringComparison]::Ordinal)) "Declining the final confirmation must stop before any format command is launched."

$initializerLayoutStart = $source.IndexOf("private void LayoutPartitionInitializationTab()", [StringComparison]::Ordinal)
$initializerLayoutEnd = $source.IndexOf("private static int MeasurePartitionInitializationLabelHeight", $initializerLayoutStart, [StringComparison]::Ordinal)
Assert-True ($initializerLayoutStart -ge 0 -and $initializerLayoutEnd -gt $initializerLayoutStart) `
    "The initializer layout method should be available to verify the WIM Apply return handoff placement."
$initializerLayout = $source.Substring($initializerLayoutStart, $initializerLayoutEnd - $initializerLayoutStart)
Assert-True ($initializerLayout.IndexOf("lblPartitionInitStep5.SetBounds", [StringComparison]::Ordinal) -lt
    $initializerLayout.IndexOf("txtPartitionInitLog.SetBounds", [StringComparison]::Ordinal) -and
    $initializerLayout.IndexOf("txtPartitionInitLog.SetBounds", [StringComparison]::Ordinal) -lt
    $initializerLayout.IndexOf("btnPartitionInitReturn.SetBounds", [StringComparison]::Ordinal) -and
    $source.Contains("Return to WIM Apply (select target partitions again)")) `
    "The close-return handoff action must follow the result log as the final stage, rather than interrupting disk setup."
Assert-True ($ui.Contains("GetApplyFormatTargetValidationError") -and $ui.Contains("GetDiskPartitions()") -and
    $ui.Contains("latestPathTarget") -and $ui.Contains("Format target changed")) "Formatting must re-query and revalidate the selected partition immediately before confirmation."
$formatFailureIndex = $ui.IndexOf("if (!formatSucceeded)", [StringComparison]::Ordinal)
$applyLaunchIndex = $ui.IndexOf("RunDismAsync(args", [StringComparison]::Ordinal)
Assert-True ($formatFailureIndex -ge 0 -and $applyLaunchIndex -gt $formatFailureIndex -and
    $ui.Substring($formatFailureIndex, $applyLaunchIndex - $formatFailureIndex).Contains("return;") -and
    $ui.Contains("formatting failed or NTFS completion could not be verified")) "Format failure must stop image apply and report possible partial data loss."
Assert-True ($ui.Contains("previous data has already been erased") -and $ui.Contains("Image apply was canceled after formatting succeeded")) "Apply failure or cancellation after a successful format must explicitly warn that previous data remains erased."
Assert-True ($source.Contains("formatTarget=") -and $source.Contains("formatFileSystem=") -and
    $ui.Contains("BuildApplyQueueOptions(cInt, cVer, cCompact, cFormatApplyTarget")) "Queued Apply must preserve opt-in format settings for later explicit confirmation."
Assert-True ($ui.Contains("pendingApplyReturn = CreateApplyReturnState") -and
    $ui.Contains("partitionInitReturnAvailable = true") -and $ui.Contains("applyForm.Close();") -and
    $ui.Contains("if (partitionInitHandoffRequested)")) "The modal Apply dialog must close before returning to the initializer."
Assert-True ($source.Contains("private void ReturnToWimApplyFromPartitionInitialization()") -and
    $source.Contains("BtnApplyImg_Click(btnApplyImg, EventArgs.Empty)") -and
    $source.Contains("btnPartitionInitReturn.Visible = partitionInitReturnAvailable") -and
    -not $source.Contains("partitionInitReturnAvailable = false")) `
    "The initializer must retain a visible return action after handoff, cancellation, or failure."
Assert-True ($ui.Contains("queuedSource = null;") -and $ui.Contains("queuedTarget = null;") -and
    $ui.Contains("queuedIndex = null;") -and $ui.Contains("queuedOptions = null;") -and
    $ui.Contains('Text = queuedTarget ?? ""') -and $ui.Contains("Checked = false") -and
    $ui.Contains("ParseOperationOptions(returningFromPartitionInit ? null : queuedOptions)") -and
    $ui.Contains("if (string.IsNullOrWhiteSpace(retainedTarget) && !returningFromPartitionInit)")) `
    "Returning must clear the old target and formatting state and must not auto-select a Windows partition."
Assert-True ($ui.Contains("if (!returningFromPartitionInit)") -and
    $ui.Contains("bootOptionIndex = returningFromPartitionInit ? -1 : 0") -and
    $ui.Contains("cAutoBoot.Enabled = cRunBcdboot.Checked && !returningFromPartitionInit")) `
    "Returning must require explicit Windows and separate boot-target reselection rather than auto-match."
Assert-True ($ui.Contains("FindRestorableApplyReturnIndex(returnState, requestedPath, images)") -and
    $ui.Contains("returnIndex <= 0") -and
    $ui.Contains("previous Index could not be safely restored")) `
    "The source Index may be restored only from the fresh image-index query and must explain when it cannot."
Assert-True ($ui.Contains("loadedImageLength") -and $ui.Contains("loadedImageLastWriteUtc") -and
    $ui.Contains("source image changed while indexes were loading")) `
    "The source file identity must be sampled around the fresh DISM query and checked again before saving return state."
Assert-True ($ui.Contains("if (applyForm.IsDisposed || !applyForm.IsHandleCreated) return;") -and
    $ui.Contains("partitionLoadVersion") -and $ui.Contains("imageLoadVersion")) `
    "Closing the modal dialog must leave async callbacks guarded against disposed and stale forms."
$handoffClick = [regex]::Match($ui, '(?s)bDiskPrep\.Click \+= \(s2, e2\) => \{(?<body>.*?)\};')
Assert-True ($handoffClick.Success -and -not $handoffClick.Groups["body"].Value.Contains("tabControl.SelectedTab")) `
    "The initializer must not be activated while its modal Apply owner remains open."
$showDialogIndex = $ui.IndexOf("applyForm.ShowDialog(this)", [StringComparison]::Ordinal)
$returnTabIndex = $ui.IndexOf("if (partitionInitHandoffRequested)", [StringComparison]::Ordinal)
Assert-True ($showDialogIndex -ge 0 -and $returnTabIndex -gt $showDialogIndex -and
    $ui.Substring($returnTabIndex).Contains("RefreshPartitionInitializationInventory();")) `
    "The initializer must activate and refresh only after ShowDialog returns."

$boundsPattern = 'Location\s*=\s*new Point\((\d+),\s*\d+\),\s*Size\s*=\s*new Size\((\d+),'
$maximumRight = 0
foreach ($match in [regex]::Matches($ui, $boundsPattern)) {
    $right = [int]$match.Groups[1].Value + [int]$match.Groups[2].Value
    if ($right -gt $maximumRight) { $maximumRight = $right }
}
Assert-True ($maximumRight -le 830) "An Apply-dialog control exceeds the scrollable layout ($maximumRight px)."

Write-Output "WIM Apply close-return source/index identity, target safety, stale snapshots, and layout fixtures passed."
