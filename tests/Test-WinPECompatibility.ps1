param(
    [string]$SourcePath = (Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"),
    [string]$CompatibilityDocPath = (Join-Path $PSScriptRoot "..\docs\WINPE_COMPATIBILITY.md"),
    [string]$PortableReadmePath = (Join-Path $PSScriptRoot "..\docs\PORTABLE_README.md"),
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.4.exe")
)

$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

$source = [System.IO.File]::ReadAllText([System.IO.Path]::GetFullPath($SourcePath))
$compatibility = [System.IO.File]::ReadAllText([System.IO.Path]::GetFullPath($CompatibilityDocPath))
$portableReadme = [System.IO.File]::ReadAllText([System.IO.Path]::GetFullPath($PortableReadmePath))

foreach ($required in @(
        "[STAThread]",
        "WindowsBuiltInRole.Administrator",
        "Verb = ""runas""",
        "private void RunDismAsync(",
        'RunProcessSequenceAsync("dism.exe"',
        "ResolveWimlibExecutablePath",
        "IntPtr.Size == 8",
        "Get-CimInstance Win32_DiskDrive",
        "Get-Disk",
        "Get-Partition",
        "Get-Volume",
        "Mount-DiskImage",
        "Dismount-DiskImage",
        "BuildVhdxTestScript",
        "New-VHD",
        "Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)",
        "ProtectedData.Protect",
        "HttpWebRequest",
        "Clipboard.SetText",
        "SetThreadExecutionState",
        "oscdimg.exe",
        "ConfirmWinPeApplyPreflight",
        "Temporary directory:",
        'Path.Combine(Environment.SystemDirectory, "dism.exe")',
        'SetWinPeRecoveryLogDestination("partition-initialize"',
        "DISKPART OUTPUT:",
        "PARTITION INITIALIZATION RESULT:",
        "The read-only PowerShell/WMI diagnostic probe exceeded its timeout.",
        "btnWinPeKit.Visible = false",
        "!isWinPe && chkShutdownOnDone"
    )) {
    Assert-True ($source.Contains($required)) "Expected WinPE dependency evidence was not found in source: $required"
}

foreach ($topic in @(
        "WinPE-NetFx",
        "WinPE PowerShell/WMI",
        "Get-Disk",
        "Mount-DiskImage",
        "oscdimg.exe",
        "Hyper-V",
        "CurrentUser",
        "ARM64",
        "Firewall"
    )) {
    Assert-True ($compatibility.Contains($topic)) "WinPE feature matrix is missing audit topic: $topic"
}
Assert-True ($portableReadme.Contains("WINPE_COMPATIBILITY.md")) "Portable README must link to the detailed WinPE audit."
Assert-True ($portableReadme.Contains("WinPE-NetFx") -and $portableReadme.Contains("Get-Partition")) "Portable README must state GUI and Storage cmdlet prerequisites."
Assert-True ($compatibility -match "(?i)Apply preflight" -and $compatibility -match "(?i)recovery log" -and
    $portableReadme -match "(?i)recovery log") "WinPE docs must explain preflight and persistent recovery-log behavior."

$bundleReadme = Join-Path (Split-Path -Parent $PortableReadmePath) "PORTABLE_README.md"
Assert-True (Test-Path -LiteralPath $bundleReadme -PathType Leaf) "Portable WinPE requirements document must remain present."

$assemblyFullPath = [System.IO.Path]::GetFullPath($AssemblyPath)
Assert-True (Test-Path -LiteralPath $assemblyFullPath -PathType Leaf) "Built app assembly was not found: $assemblyFullPath"
$assembly = [System.Reflection.Assembly]::LoadFrom($assemblyFullPath)
$mainFormType = $assembly.GetType("WimSplitterApp.MainForm", $true)
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$budgetMethod = $mainFormType.GetMethod("GetConservativeCaptureBudget", $privateStatic)
Assert-True ($null -ne $budgetMethod) "The conservative capture budget helper was not found."
Assert-True ([long]$budgetMethod.Invoke($null, [object[]]@([long]100, [long]50, $false)) -eq 100) `
    "A new capture must budget source-volume usage without an append image."
Assert-True ([long]$budgetMethod.Invoke($null, [object[]]@([long]100, [long]50, $true)) -eq 150) `
    "An append capture must add the existing WIM size to the planning budget."
Assert-True ([long]$budgetMethod.Invoke($null, [object[]]@([long]-1, [long]-2, $true)) -eq 0) `
    "Negative or unavailable sizes must not produce a negative estimate."
Assert-True ([long]$budgetMethod.Invoke($null, [object[]]@([long]::MaxValue, [long]1, $true)) -eq [long]::MaxValue) `
    "Capture-budget arithmetic must saturate instead of overflowing."

Write-Output "WinPE compatibility source and documentation fixture passed."
