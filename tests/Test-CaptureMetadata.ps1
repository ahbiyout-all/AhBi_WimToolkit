param(
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.4.exe")
)

$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

$root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$resolvedAssemblyPath = [System.IO.Path]::GetFullPath($AssemblyPath)
if (-not (Test-Path -LiteralPath $resolvedAssemblyPath -PathType Leaf)) {
    throw "Application assembly not found: $resolvedAssemblyPath"
}

$source = [System.IO.File]::ReadAllText((Join-Path $root "WimSplitter-v5.cs"))
$assembly = [System.Reflection.Assembly]::LoadFrom($resolvedAssemblyPath)
$mainFormType = $assembly.GetType("WimSplitterApp.MainForm", $true)
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$privateInstance = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$publicInstance = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance

$normalize = $mainFormType.GetMethod("NormalizeCaptureMetadata", $privateStatic)
$dismBuilder = $mainFormType.GetMethod("BuildDismCaptureArguments", $privateStatic)
$dismMetadataBuilder = $mainFormType.GetMethod("BuildDismCaptureMetadataArguments", $privateStatic)
$wimlibBuilder = $mainFormType.GetMethod("BuildWimlibCaptureArguments", $privateStatic)
$batchBuilder = $mainFormType.GetMethod("BuildDismCaptureBatchMetadataArguments", $privateStatic)
$selectResult = $mainFormType.GetMethod("SelectCapturedImageIndexInfo", $privateStatic)
$parseIndexes = $mainFormType.GetMethod("ParseWimImageIndexes", $privateInstance)
Assert-True ($null -ne $normalize -and $null -ne $dismBuilder -and $null -ne $dismMetadataBuilder -and
    $null -ne $wimlibBuilder -and $null -ne $batchBuilder -and $null -ne $selectResult -and $null -ne $parseIndexes) `
    "Capture metadata validation, engine builders, and result-index selection must be available."

$emptyMetadata = [string[]]$normalize.Invoke($null, [object[]]@("", ""))
Assert-True ($emptyMetadata[0] -eq "CapturedImage" -and $emptyMetadata[1] -eq "") `
    "Blank name/description should preserve the existing CapturedImage and empty-description defaults."
$trimmedMetadata = [string[]]$normalize.Invoke($null, [object[]]@("  Folder Image  ", "  A backup  "))
Assert-True ($trimmedMetadata[0] -eq "Folder Image" -and $trimmedMetadata[1] -eq "A backup") `
    "Metadata should trim surrounding whitespace without changing internal text."
$maxName = [string]::new([char]'n', 255)
$maxDescription = [string]::new([char]'d', 1024)
$atLimit = [string[]]$normalize.Invoke($null, [object[]]@($maxName, $maxDescription))
Assert-True ($atLimit[0].Length -eq 255 -and $atLimit[1].Length -eq 1024) `
    "Metadata at the documented app limits should be accepted."

foreach ($invalid in @(
        [object[]]@([string]::new([char]'n', 256), ""),
        [object[]]@("Valid", [string]::new([char]'d', 1025)),
        [object[]]@("Line`nBreak", ""),
        [object[]]@("Valid", "Line`rBreak"),
        [object[]]@("Tab`tName", "")
    )) {
    $rejected = $false
    try { $null = $normalize.Invoke($null, $invalid) }
    catch { $rejected = $true }
    Assert-True $rejected "Overlong metadata and embedded newline/control characters must be rejected."
}

$quotedName = 'Folder "Image"'
$description = 'A & B 100%'
$dismCapture = [string]$dismBuilder.Invoke($null, [object[]]@(
    "C:\capture source", "D:\final.wim", "D:\temp capture.wim",
    $quotedName, $description, "max", [bool]$false, " /CheckIntegrity"))
Assert-True ($dismCapture.StartsWith('/Capture-Image /ImageFile:"D:\temp capture.wim" /CaptureDir:"C:\capture source"')) `
    "DISM capture should use the staged target and correctly quote paths."
Assert-True ($dismCapture.Contains('/Name:"Folder \"Image\""') -and
    $dismCapture.Contains('/Description:"A & B 100%"') -and $dismCapture.Contains('/Compress:max')) `
    "DISM capture should safely quote name/description and pass the initial compression option."

$dismAppend = [string]$dismBuilder.Invoke($null, [object[]]@(
    "C:\capture source", "D:\existing.wim", "D:\unused-temp.wim",
    "Next Image", "", "max", [bool]$true, " /CheckIntegrity"))
Assert-True ($dismAppend.StartsWith('/Append-Image /ImageFile:"D:\existing.wim"') -and
    $dismAppend.Contains('/Name:"Next Image"') -and
    (-not $dismAppend.Contains('/Description:')) -and
    (-not $dismAppend.Contains('/Compress:'))) `
    "DISM append should apply metadata only to the new index and omit an empty description/compression switch."

$dismOptionalDescription = [string]$dismMetadataBuilder.Invoke($null, [object[]]@("Name", ""))
Assert-True ($dismOptionalDescription -eq ' /Name:"Name"') "DISM should omit an empty optional description."

$wimlibCapture = [string]$wimlibBuilder.Invoke($null, [object[]]@(
    "C:\capture source", "D:\temp capture.wim", $quotedName, $description,
    "max", [bool]$false, "", 8, [bool]$true, [bool]$true))
Assert-True ($wimlibCapture.StartsWith('capture "C:\capture source" "D:\temp capture.wim" "Folder \"Image\"" "A & B 100%"')) `
    "wimlib capture should use its IMAGE_NAME and IMAGE_DESC positional arguments with safe quoting."
Assert-True ($wimlibCapture.Contains("--compress=LZX") -and $wimlibCapture.Contains("--threads=8") -and
    $wimlibCapture.Contains("--check") -and $wimlibCapture.Contains("--boot")) `
    "wimlib capture options should remain intact beside metadata."

$wimlibAppend = [string]$wimlibBuilder.Invoke($null, [object[]]@(
    "C:\capture source", "D:\existing.wim", "Next Image", "Next description",
    "max", [bool]$true, "", 4, [bool]$true, [bool]$true))
Assert-True ($wimlibAppend.StartsWith('append "C:\capture source" "D:\existing.wim" "Next Image" "Next description"') -and
    $wimlibAppend.Contains("--threads=4") -and $wimlibAppend.Contains("--check") -and
    (-not $wimlibAppend.Contains("--compress=")) -and (-not $wimlibAppend.Contains("--boot"))) `
    "wimlib append should set only the new index metadata and retain existing append option semantics."

$batchMetadata = [string]$batchBuilder.Invoke($null, [object[]]@("Name", "Description"))
Assert-True ($batchMetadata -eq ' /Name:"Name" /Description:"Description"') `
    "Batch export should include both metadata fields."
foreach ($unsafeBatchValue in @('Name "quote"', "100%", "bang!", "line`nfeed")) {
    $rejected = $false
    try { $null = $batchBuilder.Invoke($null, [object[]]@($unsafeBatchValue, "")) }
    catch { $rejected = $true }
    Assert-True $rejected "Batch export must refuse metadata that could alter cmd.exe parsing."
}

$wimlibPath = Join-Path $root "wimlib\x64\wimlib-imagex.exe"
if (-not (Test-Path -LiteralPath $wimlibPath -PathType Leaf)) {
    throw "Bundled wimlib CLI was not found: $wimlibPath"
}
$helpStart = New-Object System.Diagnostics.ProcessStartInfo
$helpStart.FileName = $wimlibPath
$helpStart.Arguments = "capture --help"
$helpStart.UseShellExecute = $false
$helpStart.RedirectStandardOutput = $true
$helpStart.RedirectStandardError = $true
$helpStart.CreateNoWindow = $true
$helpProcess = [System.Diagnostics.Process]::Start($helpStart)
$helpText = $helpProcess.StandardOutput.ReadToEnd() + $helpProcess.StandardError.ReadToEnd()
$helpProcess.WaitForExit()
Assert-True ($helpProcess.ExitCode -eq 0 -and $helpText.Contains("IMAGE_NAME [IMAGE_DESC]")) `
    "Bundled wimlib capture help must confirm positional image-name/description support."

$uninitializedForm = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
$dismIndexFixture = @"
Deployment Image Servicing and Management tool
Index : 1
Name : Old Image
Description : Keep this index unchanged

Index : 2
Name : New "Image"
Description : Actual appended description
"@
$parsedIndexes = $parseIndexes.Invoke($uninitializedForm, [object[]]@($dismIndexFixture))
$selectArgs = New-Object object[] 2
$selectArgs[0] = $parsedIndexes
$selectArgs[1] = $true
$actualAppendedIndex = $selectResult.Invoke($null, $selectArgs)
$indexFlags = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$indexType = $actualAppendedIndex.GetType()
Assert-True ([int]$indexType.GetField("Index", $indexFlags).GetValue($actualAppendedIndex) -eq 2 -and
    [string]$indexType.GetField("Name", $indexFlags).GetValue($actualAppendedIndex) -eq 'New "Image"' -and
    [string]$indexType.GetField("Description", $indexFlags).GetValue($actualAppendedIndex) -eq "Actual appended description") `
    "Append result selection must report actual metadata from the newest Index."

$replaceArgs = New-Object object[] 2
$replaceArgs[0] = $parsedIndexes
$replaceArgs[1] = $false
$actualReplacementIndex = $selectResult.Invoke($null, $replaceArgs)
Assert-True ([int]$indexType.GetField("Index", $indexFlags).GetValue($actualReplacementIndex) -eq 1) `
    "Replacement capture should report the resulting WIM's Index 1."

Assert-True ($source.Contains('"imageDescription=" + captureMetadata[1]') -and
    $source.Contains('TryGetValue("imageDescription"') -and
    $source.Contains("ImageDescription = txtCapDescription.Text.Trim()") -and
    $source.Contains("ImageDescription = source.ImageDescription")) `
    "Capture metadata must round-trip through queue entries, profiles, and profile copies."
Assert-True ($source.Contains("txtCapDescription.AccessibleName = en ?") -and
    $source.Contains("txtCapDescription.AccessibleDescription = en")) `
    "Capture metadata accessibility text must follow the selected UI language."
Assert-True ($source.Contains("QueryWimImageIndexesAsync(outWim, (images, queryError) => {") -and
    $source.Contains("AppendTrackedOperationResult(trackedCaptureOperationId") -and
    $source.Contains("Actual result index: {0} / Name: {1} / Description: {2}")) `
    "Successful capture must query actual output metadata and add it to logs and operation history."
Assert-True ($source.Contains("lblCapDescription = new Label") -and
    $source.Contains("txtCapDescription = new TextBox") -and
    $source.Contains("MaxLength = 1024") -and
    $source.IndexOf("lblCapDescription = new Label", [System.StringComparison]::Ordinal) -lt
    $source.IndexOf("chkCapAppend = new CheckBox", [System.StringComparison]::Ordinal)) `
    "The capture tab must expose the description field before append options."

$profileType = $mainFormType.GetNestedType("CaptureProfile", [System.Reflection.BindingFlags]::Public)
$profile = [Activator]::CreateInstance($profileType)
$profileType.GetField("ImageName", $publicInstance).SetValue($profile, "Profile index")
$profileType.GetField("ImageDescription", $publicInstance).SetValue($profile, "Profile description")
$serializer = [System.Xml.Serialization.XmlSerializer]::new($profileType)
$writer = [System.IO.StringWriter]::new()
try {
    $serializer.Serialize($writer, $profile)
    $reader = [System.IO.StringReader]::new($writer.ToString())
    try {
        $reloadedProfile = $serializer.Deserialize($reader)
    } finally {
        $reader.Dispose()
    }
} finally {
    $writer.Dispose()
}
Assert-True ($profileType.GetField("ImageName", $publicInstance).GetValue($reloadedProfile) -eq "Profile index" -and
    $profileType.GetField("ImageDescription", $publicInstance).GetValue($reloadedProfile) -eq "Profile description") `
    "Capture profile XML persistence must retain both metadata values."

Write-Output "Capture metadata validation, DISM/wimlib argument parity, append behavior, actual-index reporting, queue/profile persistence, and CLI help fixtures passed. No WIM capture was run."
