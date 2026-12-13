param(
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.4.exe")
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
$instanceFields = [System.Reflection.BindingFlags]::Instance -bor [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::NonPublic
$buildArguments = $mainFormType.GetMethod("BuildWimOptimizeExportArguments", $privateStatic)
Assert-True ($null -ne $buildArguments) "WIM optimization argument builder was not found."
$buildPreview = $mainFormType.GetMethod("BuildWimOptimizePreview", $privateStatic)
Assert-True ($null -ne $buildPreview) "WIM optimization preview builder was not found."

$sourcePath = "C:\Images\source image.esd"
$temporaryPath = "C:\Images\output temporary.wim"
$commands = @($buildArguments.Invoke($null, [object[]]@($sourcePath, $temporaryPath, [int[]]@(3, 1, 2, 2))))
Assert-True ($commands.Count -eq 3) "Each unique source index must be exported once."
Assert-True ($commands[0] -match '/SourceIndex:1\b' -and $commands[1] -match '/SourceIndex:2\b' -and
    $commands[2] -match '/SourceIndex:3\b') "All source indexes must be exported in numeric order."
Assert-True (($commands -join "`n") -notmatch '/SourceIndex:all\b') "DISM Export-Image must receive numeric source indexes, not 'all'."
Assert-True ($commands[0] -match '/Compress:max\b' -and
    $commands[1] -notmatch '/Compress:' -and $commands[2] -notmatch '/Compress:') "Compression must be selected for the new temporary WIM only; later exports append using its compression."
foreach ($command in $commands) {
    Assert-True ($command.Contains(' /DestinationImageFile:"' + $temporaryPath + '"')) "Every source index must export to the same staged destination."
    Assert-True ($command.Contains(' /SourceImageFile:"' + $sourcePath + '"')) "Source paths containing spaces must remain correctly quoted."
}

$emptyRejected = $false
try {
    $buildArguments.Invoke($null, [object[]]@($sourcePath, $temporaryPath, [int[]]@()))
} catch {
    $emptyRejected = $true
}
Assert-True $emptyRejected "An empty image-index list must fail before DISM starts."

$imageType = $mainFormType.GetNestedType("WimImageIndexInfo", [System.Reflection.BindingFlags]::NonPublic)
$imageListType = [System.Collections.Generic.List``1].MakeGenericType(@($imageType))
$imageList = [Activator]::CreateInstance($imageListType)
foreach ($entry in @(@{ Index = 1; Name = "Windows Pro" }, @{ Index = 2; Name = "Windows Home" })) {
    $image = [Activator]::CreateInstance($imageType, $true)
    $imageType.GetField("Index", $instanceFields).SetValue($image, [int]$entry.Index)
    $imageType.GetField("Name", $instanceFields).SetValue($image, [string]$entry.Name)
    $imageList.Add($image)
}
$preview = [string]$buildPreview.Invoke($null, [object[]]@([long](5 * 1024 * 1024), $imageList, $null, [bool]$true))
Assert-True ($preview.Contains("Source size:") -and $preview.Contains("Image indexes: 2")) "The preview must include source size and index count."
Assert-True ($preview.Contains("Index 1: Windows Pro") -and $preview.Contains("Index 2: Windows Home")) "The preview must list index names."
Assert-True ($preview.Contains("DISM /Compress:max") -and $preview.Contains("exact size is known only after export")) "The preview must disclose compression mode and avoid an unsupported size estimate."
Assert-True ($preview.Contains("does not export or recompress")) "The preview must state that it does not export or recompress."
$localizedPreview = [string]$buildPreview.Invoke($null, [object[]]@([long](5 * 1024 * 1024), $imageList, $null, [bool]$false))
Assert-True (-not [string]::IsNullOrWhiteSpace($localizedPreview) -and $localizedPreview -ne $preview) "The preview must provide a distinct Korean presentation."
$failedPreview = [string]$buildPreview.Invoke($null, [object[]]@([long]-1, $null, "DISM metadata query failed", [bool]$true))
Assert-True ($failedPreview.Contains("Source size: unavailable") -and $failedPreview.Contains("Unavailable in preview") -and
    $failedPreview.Contains("DISM metadata query failed")) "A preview lookup failure must be disclosed without claiming metadata."

$sourceFile = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"))
$source = [System.IO.File]::ReadAllText($sourceFile, (New-Object System.Text.UTF8Encoding($false, $true)))
$start = $source.IndexOf("private void BtnWimOptimize_Click", [System.StringComparison]::Ordinal)
$executionStart = $source.IndexOf("private void StartWimOptimize", $start, [System.StringComparison]::Ordinal)
$end = $source.IndexOf("private void BtnDismCleanup_Click", $start, [System.StringComparison]::Ordinal)
Assert-True ($start -ge 0 -and $executionStart -gt $start -and $end -gt $executionStart) "WIM optimization method boundaries were not found."
$previewMethod = $source.Substring($start, $executionStart - $start)
$method = $source.Substring($executionStart, $end - $executionStart)
Assert-True ($previewMethod.Contains("QueryWimImageIndexesAsync") -and $previewMethod.Contains("BuildWimOptimizePreview") -and
    $previewMethod.Contains("StartWimOptimize(srcPath)") -and -not $previewMethod.Contains("RunProcessSequenceAsync")) "The metadata preview must be separated from and precede the export execution path."
Assert-True ($previewMethod.Contains('currentLang == "en"')) "The preview must use the active UI language."
Assert-True ($method.Contains("QueryWimImageIndexesAsync") -and $method.Contains("RunProcessSequenceAsync")) "The operation must still query indexes and execute their exports sequentially."
Assert-True ($method.Contains("DeleteTemporaryImageOutput(tempOptPath)") -and
    $method.Contains("CommitTemporaryImageOutput(tempOptPath, optPath")) "Failure cleanup and safe temporary-output promotion must remain in place."
$previewStart = $source.IndexOf("private static string BuildWimOptimizePreview", [System.StringComparison]::Ordinal)
$previewEnd = $source.IndexOf("private static List<string> BuildWimOptimizeExportArguments", $previewStart, [System.StringComparison]::Ordinal)
Assert-True ($previewStart -ge 0 -and $previewEnd -gt $previewStart) "WIM preview helper boundaries were not found."
$previewBuilder = $source.Substring($previewStart, $previewEnd - $previewStart)
Assert-True (-not $previewBuilder.Contains("Process.Start") -and -not $previewBuilder.Contains("Export-Image") -and
    -not $previewBuilder.Contains("CreateTemporaryImageOutputPath")) "Formatting the preview must not start a process, export, or create output."

Write-Output "WIM optimize metadata preview, numeric-index export sequence, and staged-output safety fixtures passed."
