param(
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.4.exe")
)

$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

$root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$source = [System.IO.File]::ReadAllText((Join-Path $root "WimSplitter-v5.cs"))
$resolvedAssemblyPath = [System.IO.Path]::GetFullPath($AssemblyPath)
if (-not (Test-Path -LiteralPath $resolvedAssemblyPath -PathType Leaf)) {
    throw "Application assembly not found: $resolvedAssemblyPath"
}

$assembly = [System.Reflection.Assembly]::LoadFrom($resolvedAssemblyPath)
$mainFormType = $assembly.GetType("WimSplitterApp.MainForm", $true)
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$nestedFlags = [System.Reflection.BindingFlags]::NonPublic
$instanceFlags = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$sourceType = $mainFormType.GetNestedType("CaptureOsSourceChoice", $nestedFlags)
$stateMethod = $mainFormType.GetMethod("GetCaptureWindowsInstallationState", $privateStatic)
$blockMethod = $mainFormType.GetMethod("GetCaptureOsSourceBlockReason", $privateStatic)
$reasonTextMethod = $mainFormType.GetMethod("GetCaptureOsSourceBlockReasonText", $privateStatic)
Assert-True ($null -ne $sourceType -and $null -ne $sourceType.GetField("QueryError", $instanceFlags) -and
    $null -ne $stateMethod -and $null -ne $blockMethod -and $null -ne $reasonTextMethod) `
    "Capture source model, query failure field, and classification methods must be available."

function New-Source {
    param(
        [string]$DriveType = "Fixed",
        [string]$State = "Offline Windows",
        [bool]$Accessible = $true,
        [string]$QueryError = "",
        [bool]$SystemDisk = $false,
        [bool]$BootDisk = $false,
        [bool]$Efi = $false,
        [bool]$Recovery = $false,
        [bool]$Offline = $false
    )
    $item = [Activator]::CreateInstance($sourceType, $true)
    $values = @{
        RootPath = "D:\"
        VolumeLabel = "Fixture OS"
        DriveType = $DriveType
        DiskNumber = 3
        PartitionNumber = 2
        IsAccessible = $Accessible
        InstallationState = $State
        QueryError = $QueryError
        IsSystemDisk = $SystemDisk
        IsBootDisk = $BootDisk
        IsEfiPartition = $Efi
        IsRecoveryPartition = $Recovery
        IsOfflineDisk = $Offline
    }
    foreach ($pair in $values.GetEnumerator()) {
        $sourceType.GetField($pair.Key, $instanceFlags).SetValue($item, $pair.Value)
    }
    $itemBlockReason = $blockMethod.Invoke($null, [object[]]@($item))
    $sourceType.GetField("BlockReason", $instanceFlags).SetValue($item, [string]$itemBlockReason)
    return $item
}

$classifications = @(
    @{ Args = @($true, $true, $true, $true, $true, $false); Expected = "Offline Windows" },
    @{ Args = @($true, $true, $true, $true, $true, $true); Expected = "Current Windows" },
    @{ Args = @($true, $false, $false, $false, $false, $false); Expected = "Unknown (no OS markers)" },
    @{ Args = @($true, $true, $false, $false, $false, $false); Expected = "Unknown (partial OS markers)" },
    @{ Args = @($false, $false, $false, $false, $false, $false); Expected = "Unknown" }
)
foreach ($case in $classifications) {
    $actual = [string]$stateMethod.Invoke($null, [object[]]$case.Args)
    Assert-True ($actual -eq $case.Expected) "Expected source marker classification '$($case.Expected)', got '$actual'."
}

$eligible = New-Source
$reason = $blockMethod.Invoke($null, [object[]]@($eligible))
Assert-True ($null -eq $reason) "A fixed, accessible offline Windows volume with complete markers should be selectable."

$current = New-Source -State "Current Windows" -SystemDisk $true -BootDisk $true
Assert-True ($null -eq $blockMethod.Invoke($null, [object[]]@($current))) `
    "The current Windows source may be listed despite system/boot status; StartCapture must require its separate confirmation."

$blockedCases = @(
    @{ Source = (New-Source -Accessible $false); Expected = "Volume root is inaccessible." },
    @{ Source = (New-Source -QueryError "Storage access denied"); ExpectedPrefix = "Storage partition/disk identity query failed:" },
    @{ Source = (New-Source -Efi $true); Expected = "EFI System partitions are not Windows image sources." },
    @{ Source = (New-Source -Recovery $true); Expected = "Recovery partitions are excluded." },
    @{ Source = (New-Source -DriveType "Removable"); Expected = "Removable media is excluded from OS-volume sources." },
    @{ Source = (New-Source -DriveType "Network"); Expected = "Network volumes are excluded from OS-volume sources." },
    @{ Source = (New-Source -State "Unknown (partial OS markers)"); Expected = "Complete Windows installation markers were not found; source is ambiguous." },
    @{ Source = (New-Source -Offline $true); Expected = "The disk is offline." },
    @{ Source = (New-Source -State "Offline Windows" -SystemDisk $true); Expected = "This volume is on a system/boot disk and is not the current Windows installation." }
)
foreach ($case in $blockedCases) {
    $actual = [string]$blockMethod.Invoke($null, [object[]]@($case.Source))
    if ($case.ContainsKey("Expected")) {
        Assert-True ($actual -eq $case.Expected) "Expected blocked reason '$($case.Expected)', got '$actual'."
    } else {
        Assert-True ($actual.StartsWith($case.ExpectedPrefix, [System.StringComparison]::Ordinal)) `
            "Storage query failure should remain explicit, got '$actual'."
    }
}

$displayMethod = $sourceType.GetMethod("GetDisplayString", $instanceFlags)
$englishDisplay = [string]$displayMethod.Invoke($eligible, [object[]]@($true))
$koreanDisplay = [string]$displayMethod.Invoke($eligible, [object[]]@($false))
$blocked = New-Source -DriveType "Removable"
$koreanBlockedDisplay = [string]$displayMethod.Invoke($blocked, [object[]]@($false))
Assert-True ($englishDisplay.Contains("D:\") -and $englishDisplay.Contains("Fixture OS") -and
    $englishDisplay.Contains("Disk 3 / Partition 2") -and $englishDisplay.Contains("Offline Windows")) `
    "The source list should show exact root, label, identity, and installation state."
Assert-True ($koreanDisplay.Contains("디스크 3 / 파티션 2") -and $koreanDisplay.Contains("오프라인 Windows") -and
    $koreanBlockedDisplay.Contains("차단:") -and $koreanBlockedDisplay.Contains("이동식")) `
    "The source list and blocked reasons should follow Korean/English UI language."

Assert-True ($source.Contains("Get-Volume -ErrorAction Stop") -and
    $source.Contains("Get-Partition -DriveLetter") -and $source.Contains("Get-Disk -Number") -and
    $source.Contains('Windows", "System32", "Config", "SYSTEM') -and
    $source.Contains('Directory.Exists(Path.Combine(root, "Windows", "WinSxS"))')) `
    "The scan should query Windows Storage inventory and inspect only bounded OS marker paths."
Assert-True ($source.Contains("btnCapScanOs.Click") -and
    $source.Contains("selected.RootPath") -and
    $source.Contains("This is the live Windows volume; a separate warning/confirmation is required before capture.") -and
    $source.Contains("Confirm live Windows source")) `
    "Selection must be explicit, preserve the manual browse path, and warn before capturing the live OS volume."
Assert-True ($source.Contains("Only local fixed volumes are supported") -and
    $source.Contains("Removable media is excluded from OS-volume sources") -and
    $source.Contains("Network volumes are excluded from OS-volume sources") -and
    $source.Contains("Required Storage cmdlet is unavailable:")) `
    "Removable/network/unsupported sources and missing WinPE Storage components must be explicitly blocked or reported."
Assert-True (-not $source.Contains('txtCapOut.Text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, folderName + ".wim")')) `
    "Selecting an OS source must not silently choose an output path inside the source volume."

Write-Output "Capture OS source picker classification, identity, exclusions, localization, explicit selection, and live-volume confirmation fixtures passed. No source volume was scanned and no WIM capture was run."
