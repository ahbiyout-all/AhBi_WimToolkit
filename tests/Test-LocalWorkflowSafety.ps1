param(
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.4.exe"),
    [string]$SourcePath = (Join-Path $PSScriptRoot "..\WimSplitter-v5.cs")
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
$privateInstance = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$form = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)

$parseOptions = $mainFormType.GetMethod("ParseOperationOptions", $privateInstance)
Assert-True ($null -ne $parseOptions) "Operation option parser was not found."
$parsed = $parseOptions.Invoke($form, [object[]]@("integrity=1`nbootMode=2`nbootTarget=Z:"))
Assert-True ($parsed["integrity"] -eq "1") "Apply options should preserve integrity selection."
Assert-True ($parsed["bootMode"] -eq "2") "Apply options should preserve selected boot mode."
Assert-True ($parsed["bootTarget"] -eq "Z:") "Apply options should preserve selected boot target."

$sanitize = $mainFormType.GetMethod("SanitizePersistentText", $privateStatic)
$pathToken = $mainFormType.GetMethod("CreatePathSummary", $privateStatic)
$protectPath = $mainFormType.GetMethod("ProtectLocalPath", $privateStatic)
$unprotectPath = $mainFormType.GetMethod("UnprotectLocalPath", $privateStatic)
 $protectContent = $mainFormType.GetMethod("ProtectLocalPathContent", $privateStatic)
 $unprotectContent = $mainFormType.GetMethod("UnprotectLocalPathContent", $privateStatic)
Assert-True ($null -ne $sanitize -and $null -ne $pathToken -and $null -ne $protectContent -and $null -ne $unprotectContent) "Privacy helpers were not found."
$privatePath = Join-Path ([System.IO.Path]::GetTempPath()) "WimSplitter-PrivateFixture\install.wim"
$safeText = $sanitize.Invoke($null, [object[]]@("Input: " + $privatePath))
Assert-True (-not $safeText.Contains($privatePath)) "Persistent summaries must not retain local absolute paths."
$summary = $pathToken.Invoke($null, [object[]]@([string]$privatePath, "source"))
Assert-True (-not $summary.Contains($privatePath)) "Path summaries must use a non-reversible token, not a path."
Assert-True ($null -ne $protectPath -and $null -ne $unprotectPath) "DPAPI path protection helpers were not found."
$protected = $protectPath.Invoke($null, [object[]]@([string]$privatePath))
Assert-True (-not $protected.Contains($privatePath)) "Persisted task paths must be encrypted."
$restored = $unprotectPath.Invoke($null, [object[]]@($protected))
Assert-True ($restored -eq [System.IO.Path]::GetFullPath($privatePath)) "Encrypted task paths should restore for the current user."
$protectedInventory = $protectContent.Invoke($null, [object[]]@([string]"Published Name: oem42.inf"))
Assert-True (-not $protectedInventory.Contains("oem42.inf")) "Servicing inventory identifiers must be encrypted at rest."
Assert-True ($unprotectContent.Invoke($null, [object[]]@($protectedInventory)) -eq "Published Name: oem42.inf") "Servicing inventory should decrypt for the current user."

$localDataType = $mainFormType.GetNestedType("LocalData", [System.Reflection.BindingFlags]::Public)
$captureProfileType = $mainFormType.GetNestedType("CaptureProfile", [System.Reflection.BindingFlags]::Public)
$operationRecordType = $mainFormType.GetNestedType("OperationRecord", [System.Reflection.BindingFlags]::Public)
Assert-True ($null -ne $localDataType -and $null -ne $captureProfileType -and $null -ne $operationRecordType) "Persistent workflow models were not found."
$localData = [Activator]::CreateInstance($localDataType)
$localDataField = $mainFormType.GetField("localData", $privateInstance)
$localDataField.SetValue($form, $localData)
$ensureProfiles = $mainFormType.GetMethod("EnsureBuiltInCaptureProfiles", $privateInstance)
$ensureProfiles.Invoke($form, @()) | Out-Null
$profiles = $localDataType.GetField("CaptureProfiles").GetValue($localData)
$deployment = @($profiles | Where-Object { $_.Name -eq "Deployment safe" })[0]
$backup = @($profiles | Where-Object { $_.Name -eq "Default" })[0]
Assert-True ($null -ne $deployment -and $deployment.IsBuiltIn -and $deployment.PurposeIndex -eq 0) "The deployment-safe profile must exist and remain built-in."
Assert-True ($deployment.Integrity -and $deployment.Verify) "Deployment-safe capture must enable integrity and post-capture verification."
Assert-True ($null -ne $backup -and $backup.IsBuiltIn -and $backup.PurposeIndex -eq 1) "The default profile must remain a backup-oriented built-in."

$auditMethod = $mainFormType.GetMethod("InspectDeploymentSourceReadOnly", $privateInstance)
$formatAuditMethod = $mainFormType.GetMethod("FormatDeploymentAudit", $privateInstance)
Assert-True ($null -ne $auditMethod -and $null -ne $formatAuditMethod) "Deployment audit helpers were not found."
$fixtureRoot = [string](Join-Path ([System.IO.Path]::GetTempPath()) ("WimSplitter-Audit-" + [Guid]::NewGuid().ToString("N")))
try {
    $documents = Join-Path $fixtureRoot "Users\FixtureUser\Documents"
    $panther = Join-Path $fixtureRoot "Windows\Panther"
    $tasks = Join-Path $fixtureRoot "Windows\System32\Tasks\Fixture"
    [System.IO.Directory]::CreateDirectory($documents) | Out-Null
    [System.IO.Directory]::CreateDirectory($panther) | Out-Null
    [System.IO.Directory]::CreateDirectory($tasks) | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $panther "unattend.xml"),
        '<unattend><ProductKey><Key>SENSITIVE-TEST-KEY</Key></ProductKey></unattend>')
    [System.IO.File]::WriteAllText((Join-Path $tasks "FixtureTask"), "fixture")
    $audit = $auditMethod.Invoke($form, [object[]]@([string]$fixtureRoot))
    $auditType = $audit.GetType()
    Assert-True ($auditType.GetField("UserProfileCount").GetValue($audit) -eq 1) "The read-only audit should count user profiles."
    Assert-True ($auditType.GetField("PersonalDataDirectoryCount").GetValue($audit) -eq 1) "The read-only audit should count personal-data folders without reading their content."
    Assert-True ($auditType.GetField("ProductKeyRiskCount").GetValue($audit) -eq 1) "The read-only audit should flag answer-file secret markers."
    Assert-True ($auditType.GetField("ScheduledTaskRiskCount").GetValue($audit) -eq 1) "The read-only audit should count task files."
    $auditText = $formatAuditMethod.Invoke($form, [object[]]@($audit))
    Assert-True (-not $auditText.Contains("SENSITIVE-TEST-KEY")) "Deployment audit output must not expose answer-file secret values."
    Assert-True (-not $auditText.Contains("FixtureUser")) "Deployment audit output must not expose account/profile names."
    Assert-True (-not $auditText.Contains($fixtureRoot)) "Deployment audit output must not expose the source path."
} finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        [System.IO.Directory]::Delete($fixtureRoot, $true)
    }
}

foreach ($fieldName in @("BeforeInventorySummary", "AfterInventorySummary", "BeforeInventoryDetailsProtected", "AfterInventoryDetailsProtected", "OptionsProtected", "Sha256", "SourceSummary", "TargetSummary")) {
    Assert-True ($null -ne $operationRecordType.GetField($fieldName)) "Operation history is missing field $fieldName."
}
$inventoryType = $mainFormType.GetNestedType("DismInventorySnapshot", [System.Reflection.BindingFlags]::NonPublic)
Assert-True ($null -ne $inventoryType) "DISM inventory snapshot type was not found."
$inventory = [Activator]::CreateInstance($inventoryType, $true)
$inventoryType.GetField("EntryCount").SetValue($inventory, 4)
$inventoryType.GetField("Sha256").SetValue($inventory, ("a" * 64))
$inventoryType.GetField("InventoryText").SetValue($inventory, "PRIVATE INVENTORY ENTRY")
$inventorySummary = $inventoryType.GetMethod("ToSummary").Invoke($inventory, @())
Assert-True ($inventorySummary.Contains("4 entries")) "Inventory summaries should retain the entry count."
Assert-True ($inventorySummary.Contains(("a" * 64))) "Inventory summaries should retain the inventory hash."
Assert-True (-not $inventorySummary.Contains("PRIVATE INVENTORY ENTRY")) "Structured inventory summaries must not retain raw inventory names."

$source = [System.IO.File]::ReadAllText([System.IO.Path]::GetFullPath($SourcePath))
foreach ($required in @(
    'record.State = "interrupted"',
    'record.State == "running" || record.State == "succeeded"',
    '"/Get-Drivers"',
    '"/Get-Packages"',
    'extension, ".cab"',
    'extension, ".msu"',
    'packageHashes.Count != packages.Length',
    'BeginTrackedOperation("apply"',
    'BeginTrackedOperation("mount"',
    'EnqueueOperation("apply"',
    'Cleanup-Wim'
)) {
    Assert-True ($source.Contains($required)) "Workflow safety invariant is missing: $required"
}

Write-Output "Local queue, privacy, profile, and servicing fixture checks passed."
