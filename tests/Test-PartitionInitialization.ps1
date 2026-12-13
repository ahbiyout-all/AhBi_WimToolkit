param(
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.8.exe")
)

$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

$resolvedAssemblyPath = [System.IO.Path]::GetFullPath($AssemblyPath)
if (-not (Test-Path -LiteralPath $resolvedAssemblyPath -PathType Leaf)) {
    throw "Application assembly not found: $resolvedAssemblyPath"
}

$assembly = [System.Reflection.Assembly]::LoadFrom($resolvedAssemblyPath)
$mainFormType = $assembly.GetType("WimSplitterApp.MainForm", $true)
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$privateInstance = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$instanceFlags = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$targetType = $mainFormType.GetNestedType("DiskInitializationTarget", [System.Reflection.BindingFlags]::NonPublic)
$choiceType = $mainFormType.GetNestedType("PartitionInitializationChoice", [System.Reflection.BindingFlags]::NonPublic)
$parseMethod = $mainFormType.GetMethod("ParseDiskInitializationOutput", $privateStatic)
$onlineStatusMethod = $mainFormType.GetMethod("IsDiskInitializationOperationalStatusReady", $privateStatic)
$shortDisplayMethod = $targetType.GetMethod("ToShortDisplayString")
$validationMethod = $mainFormType.GetMethod("GetPartitionInitializationValidationError", $privateStatic)
$minimumEspMethod = $mainFormType.GetMethod("GetPartitionInitializationMinimumEspSizeMB", $privateStatic)
$minimumDiskMethod = $mainFormType.GetMethod("CalculateMinimumPartitionInitializationDiskSizeBytes", $privateStatic)
$scriptMethod = $mainFormType.GetMethod("BuildPartitionInitializationDiskPartScript", $privateStatic)
$sameSnapshotMethod = $mainFormType.GetMethod("AreSameDiskInitializationSnapshot", $privateStatic)
$postconditionMethod = $mainFormType.GetMethod("GetPartitionInitializationPostconditionError", $privateStatic)
$presetDescriptionMethod = $mainFormType.GetMethod("GetPartitionInitializationPresetDescription", $privateStatic)
$updateSizeMethod = $mainFormType.GetMethod("UpdatePartitionInitializationSizeRules", $privateInstance)
$confirmationBuilder = $mainFormType.GetMethod("BuildPartitionInitializationConfirmation", $privateInstance)
Assert-True ($null -ne $targetType -and $null -ne $choiceType -and $null -ne $parseMethod -and $null -ne $onlineStatusMethod -and
    $null -ne $shortDisplayMethod -and $null -ne $validationMethod -and
    $null -ne $minimumEspMethod -and $null -ne $minimumDiskMethod -and $null -ne $scriptMethod -and
    $null -ne $sameSnapshotMethod -and $null -ne $postconditionMethod -and $null -ne $presetDescriptionMethod -and
    $null -ne $confirmationBuilder -and $null -ne $updateSizeMethod) `
    "Partition-initialization fixture methods were not found."

function New-DiskFixtureRow {
    param(
        [int]$Number = 4,
        [long]$SizeBytes = 68719476736,
        [string]$Style = "GPT",
        [string]$Bus = "SATA",
        [string]$Model = "Fixture Disk",
        [string]$UniqueId = "fixture-unique-id",
        [long]$LogicalSectorSize = 512,
        [long]$PhysicalSectorSize = 512,
        [string]$Fingerprint = "1,Primary,,0,1073741824,False,NTFS",
        [int]$PartitionCount = 1,
        [bool]$IsSystem = $false,
        [bool]$IsBoot = $false,
        [bool]$IsOffline = $false,
        [bool]$IsReadOnly = $false,
        [bool]$IsClustered = $false,
        [bool]$IsRemovable = $false,
        [bool]$IsExternal = $false,
        [bool]$IsPhysicalDeviceVerified = $true,
        [bool]$IsOnline = $true,
        [bool]$IsHealthy = $true,
        [string]$OperationalStatus = "Online",
        [bool]$IsDynamic = $false,
        [bool]$IsCurrentWindows = $false,
        [string]$DriveSummary = "Partition 1: D: (FIXTURE)",
        [string]$PartitionInventoryError = "",
        [string]$MediaClassification = "",
        [string]$ClassificationEvidence = ""
    )
    $encode = { param($value) [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$value)) }
    $effectiveOperationalStatus = $OperationalStatus
    if (-not $IsOnline -and $OperationalStatus -eq "Online") { $effectiveOperationalStatus = "Offline" }
    $fingerprintEncoded = & $encode $Fingerprint
    if ([string]::IsNullOrWhiteSpace($MediaClassification)) {
        if ($IsExternal -or $Bus -in @("USB", "SD", "1394")) { $MediaClassification = "External" }
        elseif (-not $IsRemovable -and $Bus -in @("ATA", "SATA", "SAS", "NVMe")) { $MediaClassification = "Internal" }
        else { $MediaClassification = "Unknown" }
    }
    if ([string]::IsNullOrWhiteSpace($ClassificationEvidence)) {
        $ClassificationEvidence = if ($MediaClassification -eq "External") { "BusType=$Bus; PNP USB/bridge evidence" }
            elseif ($MediaClassification -eq "Internal") { "BusType=$Bus; PNP identity; no external signal" }
            else { "insufficient transport evidence" }
    }
    return @(
        $Number, $SizeBytes, $Style, $IsSystem, $IsBoot, $IsOffline, $IsReadOnly, $IsClustered,
        $IsRemovable, $IsExternal, $IsPhysicalDeviceVerified, $IsDynamic, (& $encode $Bus),
        (& $encode $Model), (& $encode "fixture-serial"), (& $encode $UniqueId),
        $LogicalSectorSize, $PhysicalSectorSize, $PartitionCount, $IsCurrentWindows, $fingerprintEncoded,
        (& $encode $effectiveOperationalStatus), $IsHealthy, (& $encode $effectiveOperationalStatus),
        (& $encode $DriveSummary), (& $encode $PartitionInventoryError),
        (& $encode $MediaClassification), (& $encode $ClassificationEvidence)
    ) -join "|"
}

function Get-FixtureTarget {
    param([string]$Row)
    $parsed = $parseMethod.Invoke($null, [object[]]@($Row))
    Assert-True ($parsed.Count -eq 1) "A complete synthetic disk inventory row should parse."
    return $parsed[0]
}

$disk = Get-FixtureTarget (New-DiskFixtureRow)
Assert-True ($disk.IsPhysicalDeviceVerified -and $disk.IsOnline -and $disk.IsHealthy -and $disk.OperationalStatus -eq "Online") `
    "Physical identity and Online/Healthy status should be parsed and retained."
Assert-True ($disk.DriveSummary -eq "Partition 1: D: (FIXTURE)" -and [string]::IsNullOrEmpty($disk.PartitionInventoryError)) `
    "Volume drive letters/labels and successful partition inventory state should be preserved."
$diskNumberRows = @(
    (New-DiskFixtureRow -Number 0),
    (New-DiskFixtureRow -Number 1),
    (New-DiskFixtureRow -Number 2),
    (New-DiskFixtureRow -Number 4),
    (New-DiskFixtureRow -Number 5 -PartitionCount -1 -Fingerprint "" -DriveSummary "" -PartitionInventoryError "Access denied")
) -join "`n"
$numberedDisks = $parseMethod.Invoke($null, [object[]]@($diskNumberRows))
$parsedDiskNumbers = @($numberedDisks | ForEach-Object { $_.DiskNumber })
Assert-True (($parsedDiskNumbers -join ",") -eq "0,1,2,4,5") `
    "The parser must retain disk 2 and numbered entries across gaps, including an inaccessible disk."
Assert-True ($numberedDisks[2].DiskNumber -eq 2 -and $numberedDisks[4].PartitionCount -eq -1 -and
    $numberedDisks[4].PartitionInventoryError -eq "Access denied") `
    "Per-disk partition query failures must remain visible as blocked entries, not disappear or appear empty."
$noDriveLetters = Get-FixtureTarget (New-DiskFixtureRow -DriveSummary "No partitions / no drive letters")
Assert-True ($noDriveLetters.DriveSummary -eq "No partitions / no drive letters") `
    "A confirmed unallocated disk must remain distinguishable from unavailable volume metadata."
$longModel = Get-FixtureTarget (New-DiskFixtureRow -SizeBytes 8053063680 -Bus "USB" -Style "GPT" -IsExternal $true -IsRemovable $true `
    -Model "A very long synthetic USB disk model name that should not overflow the selector")
$shortLabel = [string]$shortDisplayMethod.Invoke($longModel, [object[]]@($true))
Assert-True ($shortLabel.Contains("Disk 4") -and $shortLabel.Contains("7.5 GB") -and
    $shortLabel.Contains("GPT") -and $shortLabel.Contains("External/USB") -and
    $shortLabel.Contains("Unclassified") -and -not $shortLabel.Contains("PNPDeviceID") -and
    -not $shortLabel.Contains("BusType=") -and -not $shortLabel.Contains("HEALTHY")) `
    "The disk dropdown row should show a concise two-line identity/classification/partition summary, not verbose evidence."
$shortLabelKorean = [string]$shortDisplayMethod.Invoke($longModel, [object[]]@($false))
$koreanUnclassifiedLabel = ([char[]]@(0xBBF8, 0xBD84, 0xB958) -join "")
Assert-True ($shortLabelKorean.Contains($koreanUnclassifiedLabel) -and
    -not $shortLabelKorean.Contains("PNPDeviceID") -and -not $shortLabelKorean.Contains("BusType=")) `
    "The Korean disk row should use concise labels and omit classification evidence."
$efiGuid = "c12a7328-f81f-11d2-ba4b-00a0c93ec93b"
$msrGuid = "e3c9e316-0b5c-4db8-817d-f92df00215ae"
$basicDataGuid = "ebd0a0a2-b9e5-4433-87c0-68b6b72699c7"
$recoveryGuid = "de94bba4-06d1-4d40-a16a-bfd50179d6ac"
$encodedSystemLabel = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("SYSTEM"))
$encodedOsLabel = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("OS"))
$encodedRecoveryLabel = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("Recovery"))
$orderedRoleFingerprint = "5,Recovery,$recoveryGuid,,1048576,False,NTFS,$encodedRecoveryLabel,False;" +
    "3,Basic,$basicDataGuid,,1000000,False,NTFS,$encodedOsLabel,True;" +
    "2,Reserved,$msrGuid,,16777216,False,,,False;" +
    "1,System,$efiGuid,,1000000,False,FAT32,$encodedSystemLabel,False"
$gappedPartitions = Get-FixtureTarget (New-DiskFixtureRow -Fingerprint $orderedRoleFingerprint -PartitionCount 4)
$gapSummary = [string]$shortDisplayMethod.Invoke($gappedPartitions, [object[]]@($true))
Assert-True ($gapSummary.Contains("EFI+MSR+Windows+Recovery")) `
    "Dropdown partition roles must use actual partition-number order, even when inventory rows arrive out of order. Actual: $gapSummary"
$noPartitionsTarget = Get-FixtureTarget (New-DiskFixtureRow -PartitionCount 0 -Fingerprint "" -DriveSummary "No partitions / no drive letters")
$noPartitionsLabel = [string]$shortDisplayMethod.Invoke($noPartitionsTarget, [object[]]@($true))
Assert-True ($noPartitionsLabel.Contains("Partitions none")) "A confirmed unallocated disk must show the expected empty marker."
$noPartitionsKorean = [string]$shortDisplayMethod.Invoke($noPartitionsTarget, [object[]]@($false))
$koreanNoPartitionsLabel = ([char[]]@(0xD30C, 0xD2F0, 0xC158, 0x20, 0xC5C6, 0xC74C) -join "")
Assert-True ($noPartitionsKorean.Contains($koreanNoPartitionsLabel)) "Korean empty state should show the expected Korean marker."
$unknownPartitionsTarget = Get-FixtureTarget (New-DiskFixtureRow -PartitionCount -1 -Fingerprint "" -DriveSummary "" -PartitionInventoryError "Access denied")
$unknownPartitionsLabel = [string]$shortDisplayMethod.Invoke($unknownPartitionsTarget, [object[]]@($true))
Assert-True ($unknownPartitionsLabel.Contains("Structure unavailable")) "An inaccessible partition list must be explicit, not shown as empty."
$unknownPartitionsKorean = [string]$shortDisplayMethod.Invoke($unknownPartitionsTarget, [object[]]@($false))
$koreanUnknownPartitionsLabel = ([char[]]@(0xAD6C, 0xC870, 0x20, 0xD655, 0xC778, 0x20, 0xBD88, 0xAC00) -join "")
Assert-True ($unknownPartitionsKorean.Contains($koreanUnknownPartitionsLabel)) "Korean unknown state should show the expected Korean marker."
$unknownRolesTarget = Get-FixtureTarget (New-DiskFixtureRow -Fingerprint "1,Basic,,0,1048576,False,,,False" -PartitionCount 1)
$unknownRoleSummary = [string]$shortDisplayMethod.Invoke($unknownRolesTarget, [object[]]@($true))
Assert-True ($unknownRoleSummary.Contains("Unclassified")) `
    "A partition lacking role evidence must remain explicitly unclassified. Actual: $unknownRoleSummary"
$rolePairTarget = Get-FixtureTarget (New-DiskFixtureRow -Fingerprint "1,Basic,$basicDataGuid,,1048576,False,NTFS,,False;2,Basic,$basicDataGuid,,1048576,False,exFAT,,False" -PartitionCount 2)
$rolePairSummary = [string]$shortDisplayMethod.Invoke($rolePairTarget, [object[]]@($true))
Assert-True ($rolePairSummary.Contains("Data+Data")) "Recognized formatted data partitions should use concise Data roles."
$roleDetailMethod = $mainFormType.GetMethod("BuildPartitionInitializationDetails", $privateInstance)
$roleForm = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
$mainFormType.GetField("currentLang", $privateInstance).SetValue($roleForm, "en")
$roleLayout = New-Object System.Windows.Forms.ComboBox
$roleLayout.Items.Add("Fixture preset") | Out-Null
$roleLayout.SelectedIndex = 0
$mainFormType.GetField("cmbPartitionInitLayout", $privateInstance).SetValue($roleForm, $roleLayout)
$roleChoice = [Activator]::CreateInstance($choiceType, $true)
$choiceType.GetField("Target", $instanceFlags).SetValue($roleChoice, $gappedPartitions)
$choiceType.GetField("IsEnglish", $instanceFlags).SetValue($roleChoice, $true)
$roleDetails = [string]$roleDetailMethod.Invoke($roleForm, [object[]]@($roleChoice, $null))
Assert-True ($roleDetails.Contains("Current partition numbers: 1+2+3+5") -and
    $roleDetails.Contains("Current partition roles: EFI+MSR+Windows+Recovery")) `
    "Detailed inventory must retain actual partition numbers and the role order used by the compact row. Actual: $roleDetails"
$roleLayout.Dispose()
$internalTarget = Get-FixtureTarget (New-DiskFixtureRow -MediaClassification "Internal" -ClassificationEvidence "BusType=SATA; device PNP identity present; no external/removable signal")
$externalTarget = Get-FixtureTarget (New-DiskFixtureRow -Bus "USB" -IsExternal $true -IsRemovable $true `
    -MediaClassification "External" -ClassificationEvidence "BusType=USB; PNPDeviceID indicates USB bridge")
$unknownTarget = Get-FixtureTarget (New-DiskFixtureRow -Bus "SATA" -MediaClassification "Unknown" -ClassificationEvidence "external bridge signal unavailable")
Assert-True ($null -eq $validationMethod.Invoke($null, [object[]]@($internalTarget, [int]1, [int]500, $false))) `
    "A positively identified internal disk may pass existing internal-disk checks."
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($externalTarget, [int]1, [int]500, $false)) -eq "external-opt-in-required" -and
    $null -eq $validationMethod.Invoke($null, [object[]]@($externalTarget, [int]1, [int]500, $true))) `
    "A positively identified USB disk requires explicit opt-in and only then may pass external eligibility."
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($unknownTarget, [int]1, [int]500, $true)) -eq "unknown-media-type") `
    "Unknown media classification must remain blocked even if the external opt-in is checked."

$choiceType = $mainFormType.GetNestedType("PartitionInitializationChoice", [System.Reflection.BindingFlags]::NonPublic)
$choiceDisplayMethod = $choiceType.GetMethod("ToString", $instanceFlags)
$drawMethod = $mainFormType.GetMethod("DrawPartitionInitializationDiskChoice", $privateInstance)
 $detailsMethod = $mainFormType.GetMethod("BuildPartitionInitializationDetails", $privateInstance)
Assert-True ($null -ne $choiceDisplayMethod -and $null -ne $drawMethod -and $null -ne $detailsMethod) `
    "Owner-drawn row and selected-detail methods were not found."
$drawForm = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
$diskCombo = New-Object System.Windows.Forms.ComboBox
$diskCombo.DrawMode = [System.Windows.Forms.DrawMode]::OwnerDrawFixed
$diskCombo.ItemHeight = 42
$drawForm.GetType().GetField("cmbPartitionInitDisk", $privateInstance).SetValue($drawForm, $diskCombo)
$presetCombo = New-Object System.Windows.Forms.ComboBox
$presetCombo.Items.Add("Fixture preset") | Out-Null
$presetCombo.SelectedIndex = 0
$drawForm.GetType().GetField("cmbPartitionInitLayout", $privateInstance).SetValue($drawForm, $presetCombo)

function New-Choice {
    param($Target)
    $choice = [Activator]::CreateInstance($choiceType, $true)
    $choiceType.GetField("Target", $instanceFlags).SetValue($choice, $Target)
    $choiceType.GetField("BlockReason", $instanceFlags).SetValue($choice, "")
    $choiceType.GetField("IsEnglish", $instanceFlags).SetValue($choice, $false)
    return $choice
}

$renderChoice = New-Choice $gappedPartitions
$choiceType.GetField("IsEnglish", $instanceFlags).SetValue($renderChoice, $true)
$renderedRowText = [string]$choiceDisplayMethod.Invoke($renderChoice, @())
$koreanGappedToken = "EFI+MSR+Windows+Recovery"
Assert-True ($renderedRowText.Contains($koreanGappedToken) -and
    -not $renderedRowText.Contains("PNPDeviceID") -and -not $renderedRowText.Contains("BusType=")) `
    "The actual ComboBox item ToString()/DrawItem input must include concise evidence-based partition roles, not numeric tokens or verbose evidence."
$detailChoice = New-Choice $externalTarget
$selectedDetails = [string]$detailsMethod.Invoke($drawForm, [object[]]@($detailChoice, $null))
Assert-True ($selectedDetails.Contains("PNPDeviceID") -and $selectedDetails.Contains("USB")) `
    "The selected-disk detail panel should retain the verbose external classification evidence omitted from list rows."
Add-Type -AssemblyName System.Windows.Forms
$renderFont = $diskCombo.Font
try {
    foreach ($listWidth in @(360, 560)) {
        $textWidth = $listWidth - 12
        foreach ($line in $renderedRowText -split "`r?`n") {
            $measured = [System.Windows.Forms.TextRenderer]::MeasureText(
                $line, $renderFont, [System.Drawing.Size]::new($textWidth, 24),
                [System.Windows.Forms.TextFormatFlags]::NoPadding)
            Assert-True ($measured.Width -le $textWidth) `
                "Each compact owner-drawn row line must fit a $listWidth-pixel list without horizontal clipping."
        }
        $bitmap = New-Object System.Drawing.Bitmap($listWidth, 42)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.Clear([System.Drawing.SystemColors]::Window)
            $diskCombo.Items.Clear()
            $diskCombo.Items.Add($renderChoice) | Out-Null
            $drawArgs = [System.Windows.Forms.DrawItemEventArgs]::new(
                $graphics, $renderFont, [System.Drawing.Rectangle]::new(0, 0, $listWidth, 42), 0,
                [System.Windows.Forms.DrawItemState]::None, [System.Drawing.SystemColors]::WindowText,
                [System.Drawing.SystemColors]::Window)
            $drawMethod.Invoke($drawForm, [object[]]@($drawArgs))
            $lowerLineInk = 0
            for ($y = 23; $y -lt 42; $y++) {
                for ($x = 0; $x -lt $listWidth; $x++) {
                    if ($bitmap.GetPixel($x, $y).ToArgb() -ne [System.Drawing.SystemColors]::Window.ToArgb()) {
                        $lowerLineInk++
                    }
                }
            }
            Assert-True ($lowerLineInk -gt 0) `
                "The actual $listWidth-pixel owner-draw path must render the second-line partition summary."
        } finally {
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }
} finally {
    $diskCombo.Dispose()
    $presetCombo.Dispose()
}
$onlineAndOk = Get-FixtureTarget (New-DiskFixtureRow -OperationalStatus "Online,OK")
$onlineAndOkError = $validationMethod.Invoke($null, [object[]]@($onlineAndOk, [int]1, [int]500, $false))
Assert-True ($onlineAndOk.IsOnline -and $null -eq $onlineAndOkError) `
    "A disk reporting both recognized benign operational states Online and OK must remain eligible. Status $($onlineAndOk.OperationalStatus), parsedOnline $($onlineAndOk.IsOnline), validation $onlineAndOkError."
$onlineUnknown = Get-FixtureTarget (New-DiskFixtureRow -OperationalStatus "Online,Unknown")
Assert-True (-not $onlineUnknown.IsOnline -and
    [string]$validationMethod.Invoke($null, [object[]]@($onlineUnknown, [int]1, [int]500, $false)) -eq "disk-not-ready") `
    "A disk with an unknown operational status alongside Online must fail closed."
$okWithoutOnline = Get-FixtureTarget (New-DiskFixtureRow -OperationalStatus "OK")
Assert-True (-not $okWithoutOnline.IsOnline) "OK without an explicit Online state is insufficient to establish readiness."
$offlineStatus = Get-FixtureTarget (New-DiskFixtureRow -IsOnline $false -OperationalStatus "Offline" -IsOffline $true)
Assert-True (-not $offlineStatus.IsOnline -and
    [string]$validationMethod.Invoke($null, [object[]]@($offlineStatus, [int]1, [int]500, $false)) -eq "offline-disk") `
    "An offline disk must remain blocked with an explicit offline reason."
Assert-True ([long]$minimumEspMethod.Invoke($null, [object[]]@($disk)) -eq 200) "512-byte logical sectors require a 200 MB Microsoft ESP minimum."
$disk4Kn = Get-FixtureTarget (New-DiskFixtureRow -LogicalSectorSize 4096 -PhysicalSectorSize 4096)
Assert-True ([long]$minimumEspMethod.Invoke($null, [object[]]@($disk4Kn)) -eq 300) "4Kn requires a 300 MB Microsoft ESP minimum."
$unknownSector = Get-FixtureTarget (New-DiskFixtureRow -LogicalSectorSize 1024 -PhysicalSectorSize 4096)
Assert-True ([long]$minimumEspMethod.Invoke($null, [object[]]@($unknownSector)) -lt 0) "Unsupported logical-sector sizes must not receive an invented minimum."

$layoutForm = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
$diskCombo = New-Object System.Windows.Forms.ComboBox
$presetCombo = New-Object System.Windows.Forms.ComboBox
$sizeInput = New-Object System.Windows.Forms.NumericUpDown
$sizeInput.Minimum = 100
$sizeInput.Maximum = 2048
$sizeLabel = New-Object System.Windows.Forms.Label
$sizeNote = New-Object System.Windows.Forms.Label
$diskCombo.Items.Add([Activator]::CreateInstance($choiceType, $true)) | Out-Null
$choice = $diskCombo.Items[0]
$choiceType.GetField("Target", $instanceFlags).SetValue($choice, $disk)
$choiceType.GetField("IsEnglish", $instanceFlags).SetValue($choice, $true)
$diskCombo.SelectedIndex = 0
$presetCombo.Items.AddRange(@("Standard UEFI/GPT", "Recommended UEFI/GPT", "Standard BIOS/MBR", "Recommended BIOS/MBR"))
$presetCombo.SelectedIndex = 1
$layoutFields = @{
    cmbPartitionInitDisk = $diskCombo
    cmbPartitionInitLayout = $presetCombo
    numPartitionInitSize = $sizeInput
    lblPartitionInitSystemSize = $sizeLabel
    lblPartitionInitSizeNote = $sizeNote
}
foreach ($key in $layoutFields.Keys) {
    $mainFormType.GetField($key, $privateInstance).SetValue($layoutForm, $layoutFields[$key])
}
$mainFormType.GetField("currentLang", $privateInstance).SetValue($layoutForm, "en")
$updateSizeMethod.Invoke($layoutForm, [object[]]@())
Assert-True ($sizeNote.Text.Contains("Microsoft minimum 200 MB") -and
    $sizeNote.Text.Contains("tool recommendation 500 MB") -and
    -not $sizeNote.Text.Contains("Microsoft minimum 300 MB")) `
    "Recommended GPT guidance must show the 512-byte-sector official minimum, not infer it from the 500 MB preset."
$choiceType.GetField("Target", $instanceFlags).SetValue($choice, $disk4Kn)
$updateSizeMethod.Invoke($layoutForm, [object[]]@())
Assert-True ($sizeNote.Text.Contains("Microsoft minimum 300 MB") -and $sizeNote.Text.Contains("tool recommendation 500 MB")) `
    "Recommended GPT guidance must show the 4Kn official minimum separately from the tool 500 MB recommendation."
$choiceType.GetField("Target", $instanceFlags).SetValue($choice, $unknownSector)
$updateSizeMethod.Invoke($layoutForm, [object[]]@())
Assert-True ($sizeNote.Text.Contains("unknown") -and
    -not $sizeNote.Text.Contains("Microsoft minimum 200 MB") -and
    -not $sizeNote.Text.Contains("Microsoft minimum 300 MB")) `
    "Unknown sector size must not be assigned a fabricated Microsoft minimum."
$diskCombo.Dispose()
$presetCombo.Dispose()
$sizeInput.Dispose()
$sizeLabel.Dispose()
$sizeNote.Dispose()

$minimumGptBytes = [long]$minimumDiskMethod.Invoke($null, [object[]]@([int]0, [int]500))
$minimumMbrBytes = [long]$minimumDiskMethod.Invoke($null, [object[]]@([int]2, [int]100))
Assert-True ($minimumGptBytes -gt $minimumMbrBytes) "GPT capacity calculation must reserve the separate MSR."
Assert-True ($null -eq $validationMethod.Invoke($null, [object[]]@($disk, [int]0, [int]200, $false))) "A sufficiently large verified internal SATA disk should be eligible for standard GPT."
Assert-True ($null -eq $validationMethod.Invoke($null, [object[]]@($disk, [int]1, [int]500, $false))) "A sufficiently large verified internal SATA disk should be eligible for recommended GPT."
Assert-True ($null -eq $validationMethod.Invoke($null, [object[]]@($disk, [int]2, [int]100, $false))) "The standard BIOS/MBR preset must use the official 100 MB minimum."
Assert-True ($null -eq $validationMethod.Invoke($null, [object[]]@($disk, [int]3, [int]500, $false))) "The recommended BIOS/MBR preset must use the 500 MB tool recommendation."
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($disk, [int]0, [int]199, $false)) -eq "invalid-system-size") "An ESP below the official minimum must be blocked."
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($disk4Kn, [int]0, [int]200, $false)) -eq "invalid-system-size") "A standard 4Kn ESP must use 300 MB rather than the 512-sector minimum."
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($disk4Kn, [int]0, [int]299, $false)) -eq "invalid-system-size") "A 4Kn ESP below 300 MB must be blocked."
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($disk, [int]2, [int]99, $false)) -eq "invalid-system-size") "An MBR system partition below the official 100 MB minimum must be blocked."

$blockedRows = @(
    @{ Row = (New-DiskFixtureRow -IsSystem $true); Code = "system-boot-disk" },
    @{ Row = (New-DiskFixtureRow -IsBoot $true); Code = "system-boot-disk" },
    @{ Row = (New-DiskFixtureRow -IsCurrentWindows $true); Code = "system-boot-disk" },
    @{ Row = (New-DiskFixtureRow -Bus "USB" -IsExternal $true -IsRemovable $true); Code = "external-opt-in-required" },
    @{ Row = (New-DiskFixtureRow -Bus "iSCSI"); Code = "unknown-media-type" },
    @{ Row = (New-DiskFixtureRow -Bus "RAID"); Code = "unknown-media-type" },
    @{ Row = (New-DiskFixtureRow -IsPhysicalDeviceVerified $false); Code = "unknown-physical-device" },
    @{ Row = (New-DiskFixtureRow -IsOnline $false -OperationalStatus "Offline"); Code = "disk-not-ready" },
    @{ Row = (New-DiskFixtureRow -IsHealthy $false -OperationalStatus "Warning"); Code = "disk-not-ready" },
    @{ Row = (New-DiskFixtureRow -IsRemovable $true); Code = "unknown-media-type" },
    @{ Row = (New-DiskFixtureRow -IsOnline $false -OperationalStatus "Offline" -IsOffline $true); Code = "offline-disk" },
    @{ Row = (New-DiskFixtureRow -IsReadOnly $true); Code = "read-only-disk" },
    @{ Row = (New-DiskFixtureRow -IsClustered $true); Code = "clustered-disk" },
    @{ Row = (New-DiskFixtureRow -IsDynamic $true); Code = "dynamic-disk" },
    @{ Row = (New-DiskFixtureRow -PartitionCount 2); Code = "unknown-partitions" },
    @{ Row = (New-DiskFixtureRow -SizeBytes 1048576); Code = "disk-too-small" }
)
foreach ($case in $blockedRows) {
    $blocked = Get-FixtureTarget $case.Row
    $actual = [string]$validationMethod.Invoke($null, [object[]]@($blocked, [int]1, [int]500, $false))
    Assert-True ($actual -eq $case.Code) "Expected blocked-disk code $($case.Code), got $actual."
}
$largeMbr = Get-FixtureTarget (New-DiskFixtureRow -SizeBytes 2199023255553)
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($largeMbr, [int]2, [int]100, $false)) -eq "mbr-capacity-limit") "MBR disks above 2 TiB must be blocked."
$externalDisk = Get-FixtureTarget (New-DiskFixtureRow -Bus "USB" -IsExternal $true -IsRemovable $true)
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($externalDisk, [int]1, [int]500, $false)) -eq "external-opt-in-required") `
    "A known external USB disk requires explicit opt-in."
Assert-True ($null -eq $validationMethod.Invoke($null, [object[]]@($externalDisk, [int]1, [int]500, $true))) `
    "A known, verified external disk may pass eligibility only after explicit opt-in."
$externalOnlineOk = Get-FixtureTarget (New-DiskFixtureRow -Bus "USB" -IsExternal $true -IsRemovable $true -OperationalStatus "Online,OK")
Assert-True ($externalOnlineOk.IsOnline -and
    [string]$validationMethod.Invoke($null, [object[]]@($externalOnlineOk, [int]1, [int]500, $false)) -eq "external-opt-in-required" -and
    $null -eq $validationMethod.Invoke($null, [object[]]@($externalOnlineOk, [int]1, [int]500, $true))) `
    "A verified Online/Healthy external USB disk requires opt-in and is eligible after opt-in."
$externalUnknownBus = Get-FixtureTarget (New-DiskFixtureRow -Bus "Unknown" -IsExternal $true -IsRemovable $true)
Assert-True ([string]$validationMethod.Invoke($null, [object[]]@($externalUnknownBus, [int]1, [int]500, $true)) -eq "unknown-bus") `
    "Unknown external connection types must remain blocked even after opt-in."
$malformedRejected = $false
try { $parseMethod.Invoke($null, [object[]]@("4|bad")) } catch { $malformedRejected = $true }
Assert-True $malformedRejected "Malformed disk inventory must fail closed."

$gptStandardScript = [string]$scriptMethod.Invoke($null, [object[]]@($disk, [int]0, [int]200, $false))
$gptRecommendedScript = [string]$scriptMethod.Invoke($null, [object[]]@($disk, [int]1, [int]500, $false))
foreach ($gptScript in @($gptStandardScript, $gptRecommendedScript)) {
    Assert-True ($gptScript.Contains("select disk 4") -and $gptScript.Contains("clean") -and
        $gptScript.Contains("convert gpt") -and $gptScript.Contains("create partition msr size=16") -and
        $gptScript.Contains("format quick fs=fat32") -and $gptScript.Contains("format quick fs=ntfs")) `
        "Both GPT presets must create ESP/FAT32, separate 16 MB MSR, and Windows/NTFS."
}
Assert-True ($gptStandardScript.Contains("create partition efi size=200") -and
    $gptRecommendedScript.Contains("create partition efi size=500")) `
    "The GPT standard and recommended presets must generate their distinct ESP sizes."
$mbrStandardScript = [string]$scriptMethod.Invoke($null, [object[]]@($disk, [int]2, [int]100, $false))
$mbrRecommendedScript = [string]$scriptMethod.Invoke($null, [object[]]@($disk, [int]3, [int]500, $false))
foreach ($mbrScript in @($mbrStandardScript, $mbrRecommendedScript)) {
    Assert-True ($mbrScript.Contains("convert mbr") -and $mbrScript.Contains("active") -and
        $mbrScript.Contains("label=`"System Reserved`"") -and $mbrScript.Contains("label=`"Windows`"")) `
        "Both MBR presets must create an active NTFS system partition and separate Windows partition."
}
Assert-True ($mbrStandardScript.Contains("create partition primary size=100") -and
    $mbrRecommendedScript.Contains("create partition primary size=500")) `
    "The MBR standard and recommended presets must generate distinct system-partition sizes."
for ($preset = 0; $preset -lt 4; $preset++) {
    $description = [string]$presetDescriptionMethod.Invoke($null, [object[]]@($preset, $true))
    $presetStyles = @("UEFI/GPT", "UEFI/GPT", "BIOS/MBR", "BIOS/MBR")
    Assert-True (-not [string]::IsNullOrWhiteSpace($description) -and
        $description.Contains($presetStyles[$preset])) `
        "Each preset must describe its exact firmware and partition-style structure."
}
$confirmationForm = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
$languageField = $mainFormType.GetField("currentLang", $privateInstance)
$languageField.SetValue($confirmationForm, "en")
$confirmationText = [string]$confirmationBuilder.Invoke($confirmationForm, [object[]]@($disk, [int]1, [int]500))
Assert-True ($confirmationText.Contains("Target: Disk 4") -and
    $confirmationText.Contains("Current volumes/drives: Partition 1: D: (FIXTURE)") -and
    $confirmationText.Contains("Recommended UEFI/GPT") -and
    $confirmationText.Contains("EXTERNAL/USB DISK:") -eq $false) `
    "Internal confirmation must show exact disk, model, capacity, current volume and selected preset without an external warning."
$externalConfirmation = [string]$confirmationBuilder.Invoke($confirmationForm, [object[]]@($externalDisk, [int]3, [int]500))
Assert-True ($externalConfirmation.Contains("BIOS/MBR") -and $externalConfirmation.Contains("EXTERNAL/USB DISK:")) `
    "External confirmation must display the selected MBR preset and stronger data-loss warning."

$changed = Get-FixtureTarget (New-DiskFixtureRow -Fingerprint "1,Primary,,0,1073741824,False,NTFS;2,Primary,,0,1,False,")
Assert-True (-not [bool]$sameSnapshotMethod.Invoke($null, [object[]]@($disk, $changed))) "Any changed partition inventory must invalidate a stale snapshot."
Assert-True (-not [bool]$sameSnapshotMethod.Invoke($null, [object[]]@($disk, $null))) "A missing/stale disk must not match the selected snapshot."
$changedHealth = Get-FixtureTarget (New-DiskFixtureRow -IsHealthy $false -OperationalStatus "Warning")
Assert-True (-not [bool]$sameSnapshotMethod.Invoke($null, [object[]]@($disk, $changedHealth))) "A changed health state must invalidate a stale disk snapshot."
$changedDriveSummary = Get-FixtureTarget (New-DiskFixtureRow -DriveSummary "Partition 1: E: (CHANGED)")
Assert-True (-not [bool]$sameSnapshotMethod.Invoke($null, [object[]]@($disk, $changedDriveSummary))) `
    "A changed volume letter/label must invalidate stale displayed inventory before confirmation."
$changedInventoryError = Get-FixtureTarget (New-DiskFixtureRow -PartitionCount -1 -Fingerprint "" -DriveSummary "" -PartitionInventoryError "Access denied")
Assert-True (-not [bool]$sameSnapshotMethod.Invoke($null, [object[]]@($disk, $changedInventoryError))) `
    "A per-disk partition query error must invalidate a previously complete snapshot."

$mb = 1024L * 1024L
$gptAfterFingerprint = @(
    "1,Reserved,c12a7328-f81f-11d2-ba4b-00a0c93ec93b,0,$(500L * $mb),False,FAT32",
    "2,Reserved,e3c9e316-0b5c-4db8-817d-f92df00215ae,0,$(16L * $mb),False,",
    "3,Primary,ebd0a0a2-b9e5-4433-87c0-68b6b72699c7,0,$(20L * 1024L * $mb),False,NTFS"
) -join ";"
$gptAfter = Get-FixtureTarget (New-DiskFixtureRow -Style "GPT" -Fingerprint $gptAfterFingerprint -PartitionCount 3)
Assert-True ($null -eq $postconditionMethod.Invoke($null, [object[]]@($disk, $gptAfter, [int]1, [int]500))) `
    "GPT postcondition must accept verified ESP/MSR/Windows roles and file systems."
$badGptAfter = Get-FixtureTarget (New-DiskFixtureRow -Style "GPT" -Fingerprint $gptAfterFingerprint.Replace("FAT32", "NTFS") -PartitionCount 3)
Assert-True ($null -ne $postconditionMethod.Invoke($null, [object[]]@($disk, $badGptAfter, [int]1, [int]500))) `
    "GPT postcondition must reject an incorrectly formatted ESP."

$mbrAfterFingerprint = @(
    "1,Primary,,7,$(500L * $mb),True,NTFS",
    "2,Primary,,7,$(20L * 1024L * $mb),False,NTFS"
) -join ";"
$mbrAfter = Get-FixtureTarget (New-DiskFixtureRow -Style "MBR" -Fingerprint $mbrAfterFingerprint -PartitionCount 2)
Assert-True ($null -eq $postconditionMethod.Invoke($null, [object[]]@($disk, $mbrAfter, [int]3, [int]500))) `
    "MBR postcondition must accept an active NTFS system partition and separate Windows partition."
$badMbrAfter = Get-FixtureTarget (New-DiskFixtureRow -Style "MBR" -Fingerprint $mbrAfterFingerprint.Replace(",True,", ",False,") -PartitionCount 2)
Assert-True ($null -ne $postconditionMethod.Invoke($null, [object[]]@($disk, $badMbrAfter, [int]3, [int]500))) `
    "MBR postcondition must reject a system partition that is not active."

$sourcePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"))
$source = [System.IO.File]::ReadAllText($sourcePath, (New-Object System.Text.UTF8Encoding($false, $true)))
$koreanToolRecommendation = ([char]0xB3C4).ToString() + ([char]0xAD6C).ToString() + " " +
    ([char]0xAD8C).ToString() + ([char]0xC7A5).ToString() + " 500MB"
Assert-True ($source.Contains("tabControl.TabPages.Add(tabPartitionInit)") -and
    $source.Contains("tabControl.SelectedTab = tabPartitionInit;")) "The initializer must be available from the main tab strip and WIM Apply helper."
Assert-True ($source.Contains("Microsoft minimum {0} MB") -and
    $source.Contains("Microsoft minimum 100 MB") -and
    $source.Contains("unformatted 16 MB MSR") -and
    $source.Contains("No WinRE/recovery partition is created") -and
    $source.Contains($koreanToolRecommendation)) "UI must distinguish official minima, tool recommendations, MSR, and omitted recovery partitions."
Assert-True ($source.Contains("Dynamic|LDM") -and
    $source.Contains("-notin @('Basic','System','Reserved','Recovery','Logical','Extended')")) `
    "Dynamic/LDM and unrecognized existing partition types must be blocked."
Assert-True ($source.Contains("$" + "physical = @(Get-CimInstance Win32_DiskDrive -ErrorAction Stop)") -and
    $source.Contains("Windows SystemDrive could not be mapped to a physical disk") -and
    $source.Contains("Disk query failed") -and $source.Contains("Windows returned no physical disks")) `
    "Physical inventory and OS-disk lookup failures must be explicit, not converted to empty/success states."
Assert-True ($source.Contains("IsExternal = parseBool(9)") -and
    $source.Contains("MediaClassification = decode(26)") -and
    $source.Contains("ClassificationEvidence = decode(27)") -and
    $source.Contains("IsPhysicalDeviceVerified = parseBool(10)") -and
    $source.Contains("IsOnline = IsDiskInitializationOperationalStatusReady(operationalStatus)") -and
    $source.Contains("IsHealthy = parseBool(22)") -and
    $source.Contains("operationalStatusEncoded") -and
    -not $source.Contains("@($d.OperationalStatus).Count -eq 1") -and
    $source.Contains("Found {0} disks. Blocked disks remain in the list") -and
    $source.Contains("DrawMode = DrawMode.OwnerDrawFixed") -and
    $source.Contains("choice.BlockReason")) `
    "Every returned disk must stay visible with its physical/external state and blocked reason."
Assert-True ($source.Contains("Get-Disk | Sort-Object Number | ForEach-Object") -and
    $source.Contains('try { $parts = @(Get-Partition -DiskNumber $d.Number -ErrorAction Stop') -and
    $source.Contains('$partitionError = $_.Exception.Message') -and
    $source.Contains("volume information unavailable") -and
    $source.Contains("$" + "driveSummaryEncoded") -and
    $source.Contains("$" + "partitionErrorEncoded")) `
    "Inventory must enumerate every disk number, retain per-disk query failures, and distinguish unknown volume metadata from no drive letter."
Assert-True ($source.Contains("PNPDeviceID indicates USB/SD/1394 transport or bridge") -and
    $source.Contains("InterfaceType=") -and $source.Contains("MediaType=") -and
    $source.Contains("$" + "mediaClass = 'Unknown'") -and
    $source.Contains("$" + "mediaClass = 'Internal'") -and
    $source.Contains("$" + "mediaClass = 'External'") -and
    $source.Contains("insufficient transport evidence") -and
    $source.Contains("MediaClassification, `"Internal`"") -and
    $source.Contains("MediaClassification, `"External`"")) `
    "Internal/external classification must use multiple transport and device signals and unknown evidence must fail closed."
Assert-True ($source.Contains("Current partition structure: {5}") -and
    $source.Contains("Current volumes/drives: {6}") -and
    $source.Contains("New preset structure: {8}") -and
    $source.Contains("MessageBoxButtons.OKCancel") -and
$source.Contains("FindPartitionInitializationNumberIndex(cmbPartitionInitTargetNumber") -and
$source.Contains("FindPartitionInitializationDiskIndex(cmbPartitionInitDisk, numberChoice.DiskNumber)") -and
$source.Contains("selectedNumber.DiskNumber != selected.DiskNumber") -and
    ($source.Contains("GetPartitionInitializationConfirmationToken") -eq $false)) `
    "The final OK/Cancel confirmation must identify current volumes and the exact selected preset without a typed phrase."
Assert-True ($source.Contains("Allow verified external/USB disk (off by default)") -and
    $source.Contains("EXTERNAL/USB DISK: Every existing partition") -and
    $source.Contains("GetPartitionInitializationValidationError(immediatelyBefore, layoutIndex,")) `
    "External targets require explicit opt-in, a stronger warning, and final revalidation."
$initializerStart = $source.IndexOf("private void InitializePartitionInitializationTab", [StringComparison]::Ordinal)
$initializerEnd = $source.IndexOf("private bool IsReadOnlyDrive", $initializerStart, [StringComparison]::Ordinal)
$initializerSource = $source.Substring($initializerStart, $initializerEnd - $initializerStart)
Assert-True ($initializerSource.Contains("not a secure erase") -and
    $initializerSource.Contains("does not overwrite all data areas") -and
    -not $initializerSource.Contains("permanently erased")) `
    "Initializer warnings must distinguish partition removal from secure data erasure."
Assert-True ($initializerSource.Contains("Blocked entries use warning colors") -and
    $initializerSource.Contains("Color fore = selected ? SystemColors.HighlightText")) `
    "Blocked entries must be described accurately and remain readable when selected."
$languageStart = $source.IndexOf("private void ApplyLanguage(string lang)", [StringComparison]::Ordinal)
$languageEnd = $source.IndexOf("// Helper & Preview", $languageStart, [StringComparison]::Ordinal)
$languageSource = $source.Substring($languageStart, $languageEnd - $languageStart)
Assert-True ($source.Contains("ToDisplayString(bool english)") -and
    $source.Contains("Disk {0} | {1} | {2:N1} GB") -and
    $languageSource.Contains("This is not a secure erase") -and
    -not $languageSource.Contains("All existing partitions and data will be erased") -and
    $languageSource.Contains("linkPartitionInitDocs.Text = en") -and
    $languageSource.Contains("lblPartitionInitLog.Text = en")) `
    "The disk list, static warning, documentation link, and operation-log label must follow the selected UI language."
$presetUiStart = $languageSource.IndexOf("cmbPartitionInitLayout.Items.AddRange(en", [StringComparison]::Ordinal)
$presetUiEnd = $languageSource.IndexOf("});", $presetUiStart, [StringComparison]::Ordinal)
$presetUiSource = if ($presetUiStart -ge 0 -and $presetUiEnd -gt $presetUiStart) {
    $languageSource.Substring($presetUiStart, $presetUiEnd - $presetUiStart)
} else { "" }
$standardPresetLabels = [regex]::Matches($presetUiSource, '"Standard').Count
$recommendedPresetLabels = [regex]::Matches($presetUiSource, '"Recommended').Count
$hasCompactPresetText = $standardPresetLabels -eq 2 -and $recommendedPresetLabels -eq 2
$hasVisibleFreeformSizeInput = $source.Contains("tab.Controls.Add(numPartitionInitSize)")
Assert-True ($hasCompactPresetText -and -not $hasVisibleFreeformSizeInput) `
    "The UI must use exactly two standard and two recommended preset labels instead of free-form sizing controls. Standard=$standardPresetLabels recommended=$recommendedPresetLabels visibleSizeInput=$hasVisibleFreeformSizeInput."
Assert-True ($source.Contains("SetTaskRunningState(true, null);") -and
    $source.Contains("GetDiskInitializationTargets();") -and
    $source.Contains("AreSameDiskInitializationSnapshot(selected, refreshed)") -and
    $source.Contains("BuildPartitionInitializationConfirmation(latest, layoutIndex, systemSizeMB)") -and
    $source.Contains("BeginPartitionInitializationExecution(latest, layoutIndex, systemSizeMB, allowExternal)")) `
    "The operation must lock other tasks, refresh the exact target, and require a separate confirmation before execution."
Assert-True ($source.Contains('FileName = Path.Combine(Environment.SystemDirectory, "diskpart.exe")') -and
    $source.Contains('Arguments = "/s \"" + scriptPath + "\""')) `
    "DiskPart execution must remain in the explicitly confirmed operation path."
$executeStart = $source.IndexOf("private void ExecutePartitionInitialization()", [StringComparison]::Ordinal)
$diskPartStart = $source.IndexOf('FileName = Path.Combine(Environment.SystemDirectory, "diskpart.exe")', [StringComparison]::Ordinal)
$executeEnd = $source.IndexOf("private void BeginPartitionInitializationExecution", $executeStart, [StringComparison]::Ordinal)
$confirmationIndex = $source.IndexOf("BuildPartitionInitializationConfirmation(latest, layoutIndex, systemSizeMB)", $executeStart, [StringComparison]::Ordinal)
$launchIndex = $source.IndexOf("BeginPartitionInitializationExecution(latest, layoutIndex, systemSizeMB, allowExternal)", $executeStart, [StringComparison]::Ordinal)
Assert-True ($executeStart -ge 0 -and $executeEnd -gt $executeStart -and $confirmationIndex -gt $executeStart -and
    $launchIndex -gt $confirmationIndex -and $diskPartStart -gt $executeEnd) `
    "The final confirmation and affirmative choice must precede the only DiskPart launch path."
Assert-True ($source.Contains("if (confirmation != DialogResult.OK)") -and
    $source.Contains("DiskPart was not run and no changes were made.") -and
    $source.Contains("No automatic retry was made") -and
    $source.Contains("the disk may be partially changed")) `
    "Cancel and failure paths must report no execution or possible partial changes without retrying."
$executionStart = $source.IndexOf("private void BeginPartitionInitializationExecution", [StringComparison]::Ordinal)
$executionEnd = $source.IndexOf("private bool IsReadOnlyDrive", $executionStart, [StringComparison]::Ordinal)
$executionSource = $source.Substring($executionStart, $executionEnd - $executionStart)
Assert-True ($executionSource.Contains("RefreshPartitionInitializationInventory();") -and
    $executionSource.Contains("finalVerified")) `
    "The disk inventory must be refreshed after both successful and potentially partial operations."
Assert-True (-not $source.Contains("ShowDiskPartitionHelper")) "The prior unsafe modal initializer must be removed."
Assert-True ($source.Contains("if (!CanStartPartitionInitializationHandoff(partitionInitHandoffRequested, applyForm.IsDisposed)) return;") -and
    $source.Contains("applyForm.Close();") -and
    $source.Contains("if (partitionInitHandoffRequested)") -and
    $source.Contains("if (partitionInitInventoryLoading) return;")) `
    "The modal handoff must close once, then let the guarded initializer refresh run without duplicate concurrent inventory queries."
Assert-True ($source.Contains("partitionInitPanel.Controls.Add(lblPartitionInitStatus)") -and
    $source.Contains("partitionInitPanel.Controls.Add(cmbPartitionInitDisk)") -and
    $source.Contains("partitionInitPanel.Controls.Add(cmbPartitionInitTargetNumber)") -and
    -not $source.Contains("partitionInitPanel.Controls.Add(numPartitionInitSize)") -and
    -not $source.Contains("txtPartitionInitPreview") -and
    -not $source.Contains("lblPartitionInitPreviewLabel") -and
    $source.Contains("BuildPartitionInitializationDiskPartScript(confirmedTarget") -and
    $source.Contains("partitionInitPanel.Controls.Add(txtPartitionInitLog)") -and
    -not $source.Contains("partitionInitPanel.Controls.Add(txtPartitionInitConfirm)") -and
    $source.Contains("1. Select target disk") -and
    $source.Contains("3. Choose partition layout") -and
    $source.Contains("4. Confirm and initialize") -and
    $source.Contains("5. Result and log") -and
    $source.Contains("tab.Resize += (s, e) => LayoutPartitionInitializationTab()") -and
    $source.Contains("AutoScrollMinSize = new Size(partitionInitPanel.Width + 16, partitionInitPanel.Height + 16)")) `
    "The initializer must expose synchronized target selection and ordered numbered stages in a reflowing scrollable panel."

Write-Output "Partition initializer fixture parsing, sizing, role labels, blocking, script generation, stale snapshots, postconditions, and UI safety checks passed. No DiskPart or disk operation was run."
