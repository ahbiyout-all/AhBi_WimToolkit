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
$formatMethod = $mainFormType.GetMethod("FormatUnmountFailureReport", $staticFlags)
$tailMethod = $mainFormType.GetMethod("GetLastTextLines", $staticFlags)
Assert-True ($null -ne $formatMethod) "Unmount failure report formatter was not found."
Assert-True ($null -ne $tailMethod) "Process output tail helper was not found."

$reportArgs = [object[]]@(
    $false,
    -1052638953,
    $null,
    "DISM output fixture: unmount failed",
    0,
    $null,
    "Mounted WIM info fixture: C:\mount",
    "Exists, 4 entries",
    $false,
    "C:\scratch (directory exists)",
    "C:\Windows\Logs\DISM\dism.log",
    "2026-12-10 20:00:00, Error fixture"
)
$discardReport = $formatMethod.Invoke($null, $reportArgs)
Assert-True ($discardReport.Contains("/Discard")) "The report must identify the selected discard operation."
Assert-True ($discardReport.Contains("-1052638953 (HRESULT 0xC1420117)")) "The signed exit code must be rendered as its HRESULT."
Assert-True ($discardReport.Contains("application still has files open there")) "The report must explain the standard 0xC1420117 open-handle cause."
Assert-True ($discardReport.Contains("does not identify which process")) "The report must not claim to know which application holds files open."
Assert-True ($discardReport.Contains("not elevated")) "The report must distinguish administrator-token status."
Assert-True ($discardReport.Contains("C:\scratch (directory exists)")) "The report must include the configured scratch path status."
Assert-True ($discardReport.Contains("Mounted WIM info fixture")) "The report must include the read-only mounted-image query output."
Assert-True ($discardReport.Contains("No /Cleanup-Wim or other forced cleanup was run.")) "The report must confirm no forced cleanup was attempted."
Assert-True ($discardReport.Contains("Do not assume changes were committed or discarded")) "The report must warn that failed unmount does not establish image state."

$commitArgs = [object[]]@(
    $true,
    -1052638953,
    $null,
    "",
    1,
    "status query failed",
    "",
    "Directory does not exist.",
    $true,
    "System default",
    "dism.log",
    ""
)
$commitReport = $formatMethod.Invoke($null, $commitArgs)
Assert-True ($commitReport.Contains("/Commit")) "The report must distinguish commit from discard."
Assert-True ($commitReport.Contains("status query failed")) "The report must surface diagnostic-query errors."

$tail = $tailMethod.Invoke($null, [object[]]@("first`r`nsecond`r`nthird`r`nfourth", 2))
Assert-True ($tail -eq "third`r`nfourth") "The log view should retain only the requested trailing lines."

Write-Output "WIM unmount diagnostics fixture tests passed."
