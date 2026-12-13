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
$instanceFlags = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$buildMethod = $mainFormType.GetMethod("BuildLabConfigRunSynchronousXml", $staticFlags)
$previewMethod = $mainFormType.GetMethod("BuildLabConfigSelectionPreview", $staticFlags)
$conflictMethod = $mainFormType.GetMethod("HasLabConfigOptionConflict", $staticFlags)
$detectKeysMethod = $mainFormType.GetMethod("GetLabConfigBypassKeys", $staticFlags)
$parseMethod = $mainFormType.GetMethod("ParseWimImageIndexes", $instanceFlags)
$resolveIndexMethod = $mainFormType.GetMethod("TryGetValidatedImageIndex", $staticFlags)
Assert-True ($null -ne $buildMethod) "LabConfig XML builder was not found."
Assert-True ($null -ne $previewMethod) "LabConfig selection preview helper was not found."
Assert-True ($null -ne $conflictMethod) "LabConfig option conflict helper was not found."
Assert-True ($null -ne $detectKeysMethod) "LabConfig XML key detector was not found."
Assert-True ($null -ne $parseMethod) "WIM index parser was not found."
Assert-True ($null -ne $resolveIndexMethod) "Validated Index selection helper was not found."

$emptyXml = $buildMethod.Invoke($null, [object[]]@($false, $false, $false))
Assert-True ([string]::IsNullOrEmpty($emptyXml)) "All-off options must emit no LabConfig commands."

$cases = @(
    @{ Tpm = $true; Ram = $false; SecureBoot = $false; Key = "BypassTPMCheck" },
    @{ Tpm = $false; Ram = $true; SecureBoot = $false; Key = "BypassRAMCheck" },
    @{ Tpm = $false; Ram = $false; SecureBoot = $true; Key = "BypassSecureBootCheck" }
)

foreach ($case in $cases) {
    $xml = $buildMethod.Invoke($null, [object[]]@($case.Tpm, $case.Ram, $case.SecureBoot))
    Assert-True ($xml.Contains($case.Key)) "Selected option did not emit $($case.Key)."
    foreach ($otherCase in $cases) {
        if ($otherCase.Key -ne $case.Key) {
            Assert-True (-not $xml.Contains($otherCase.Key)) "Unselected option unexpectedly emitted $($otherCase.Key)."
        }
    }
}

$combinedXml = $buildMethod.Invoke($null, [object[]]@($true, $true, $true))
$wrappedXml = "<root xmlns='urn:schemas-microsoft-com:unattend'>" + $combinedXml + "</root>"
$xmlDocument = New-Object System.Xml.XmlDocument
$xmlDocument.LoadXml($wrappedXml)
$commands = $xmlDocument.SelectNodes("//*[local-name()='RunSynchronousCommand']")
Assert-True ($commands.Count -eq 3) "Selecting all options must emit exactly three commands."
for ($i = 0; $i -lt $commands.Count; $i++) {
    $order = $commands[$i].SelectSingleNode("./*[local-name()='Order']").InnerText
    Assert-True ($order -eq [string]($i + 1)) "RunSynchronous command order must be sequential."
}
Assert-True (-not $combinedXml.Contains("BypassCPUCheck")) "The generator must not emit an unsupported CPU bypass."
Assert-True (-not $combinedXml.Contains("BypassStorageCheck")) "The generator must not emit an unsupported storage bypass."
Assert-True ($previewMethod.Invoke($null, [object[]]@($false, $false, $false)) -eq "") "The LabConfig preview must be empty by default."
$allPreview = [string]$previewMethod.Invoke($null, [object[]]@($true, $true, $true))
Assert-True ($allPreview -eq "BypassTPMCheck, BypassRAMCheck, BypassSecureBootCheck") "The preset preview must list only the three explicitly offered check keys."
$sameOptions = [object[]]@($allPreview, $true, $true, $true)
Assert-True (-not $conflictMethod.Invoke($null, $sameOptions)) "Matching current XML and generator options must not be reported as a conflict."
$differentOptions = [object[]]@($allPreview, $false, $false, $false)
Assert-True ($conflictMethod.Invoke($null, $differentOptions)) "Mismatched current XML and generator options must be reported as a conflict."
$cpuConflict = [object[]]@("BypassCPUCheck", $false, $false, $false)
Assert-True ($conflictMethod.Invoke($null, $cpuConflict)) "Unverified CPU keys in current XML must not be silently overwritten."
$storageKeys = $detectKeysMethod.Invoke($null, [object[]]@("BypassStorageCheck"))
Assert-True ($storageKeys.Length -eq 1 -and $storageKeys[0] -eq "BypassStorageCheck") "Unverified storage keys must be detected for warning/confirmation."

$sourcePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"))
$source = [System.IO.File]::ReadAllText($sourcePath)
foreach ($name in @("cBypassTpm", "cBypassSecureBoot", "cBypassRam")) {
    $pattern = "CheckBox\s+" + [regex]::Escape($name) + "\s*=\s*new CheckBox\s*\{(?:(?!\};).)*Checked\s*=\s*false"
    Assert-True ([regex]::IsMatch($source, $pattern, [System.Text.RegularExpressions.RegexOptions]::Singleline)) "$name must default to off."
}
Assert-True ($source.Contains("ConfirmLabConfigBypass(sourceXml")) "Copying an answer file to USB must require explicit confirmation when bypass keys are present."
Assert-True ([regex]::IsMatch($source, "CheckBox\s+cLabConfigPreset\s*=\s*new CheckBox\s*\{(?:(?!\};).)*Checked\s*=\s*false", [System.Text.RegularExpressions.RegexOptions]::Singleline)) "The LabConfig preset must default to off."
$koreanPreviewLabel = -join @([char]0xBBF8, [char]0xB9AC, [char]0xBCF4, [char]0xAE30, " (windowsPE): ")
Assert-True ($source.Contains("Preview (windowsPE): ") -and $source.Contains($koreanPreviewLabel)) "The LabConfig preview must identify the windowsPE pass in both languages."
Assert-True ($source.Contains('findstr /i /c:\"BypassTPMCheck\" /c:\"BypassRAMCheck\" /c:\"BypassSecureBootCheck\" /c:\"BypassCPUCheck\" /c:\"BypassStorageCheck\"')) "The generated WinPE apply helper must detect supported and unverified LabConfig keys."
Assert-True ($source.Contains("unverifiedKeys.Length == 0")) "Unverified CPU/storage key confirmations must be handled distinctly."
Assert-True ($source.Contains("HasLabConfigOptionConflict(previous")) "Generating from options must warn when existing XML has mismatched bypass settings."
Assert-True (-not $source.Contains("cApplyUnattend.Checked = true")) "Image apply must not enable answer-file application automatically."
Assert-True ([regex]::IsMatch($source, "CheckBox\s+cApplyUnattend\s*=\s*new CheckBox\s*\{(?:(?!\};).)*Checked\s*=\s*false", [System.Text.RegularExpressions.RegexOptions]::Singleline)) "Image apply answer-file application must default to off."

$uninitializedForm = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
$koreanNameLabel = -join @([char]0xC774, [char]0xB984)
$koreanDescriptionLabel = -join @([char]0xC124, [char]0xBA85)
$koreanArchitectureLabel = -join @([char]0xC544, [char]0xD0A4, [char]0xD14D, [char]0xCC98)
$koreanVersionLabel = -join @([char]0xBC84, [char]0xC804)
$sampleDismOutput = @(
    "Deployment Image Servicing and Management tool",
    "Index : 1",
    "Name : Captured Base",
    "Description : Windows 11 Pro",
    "Architecture : x64",
    "Version : 10.0.26100.1",
    "Index : 3",
    ($koreanNameLabel + " : Captured Newest"),
    ($koreanDescriptionLabel + " : Windows 11 Enterprise"),
    ($koreanArchitectureLabel + " : x64"),
    ($koreanVersionLabel + " : 10.0.26100.1")
) -join "`r`n"
$images = $parseMethod.Invoke($uninitializedForm, [object[]]@($sampleDismOutput))
Assert-True ($images.Count -eq 2) "The DISM parser should return both image indexes."
Assert-True ($images[1].Index -eq 3) "The last image index should be the appended image index."
Assert-True ($images[1].Name -eq "Captured Newest") "The appended image name should be retained."
Assert-True ($images[1].Description -eq "Windows 11 Enterprise") "The image description/edition should be retained."
Assert-True ($images[1].Architecture -eq "x64") "The image architecture should be retained."
Assert-True ($images[1].Version -eq "10.0.26100.1") "The image Windows version should be retained."

$failureMethod = $mainFormType.GetMethod("BuildWimInfoFailure", $staticFlags)
Assert-True ($null -ne $failureMethod) "WIM query diagnostics formatter was not found."
$failure = $failureMethod.Invoke($null, [object[]]@(-2, "DISM output diagnostic", "stderr diagnostic"))
Assert-True ($failure.Contains("exit code -2") -and $failure.Contains("DISM output diagnostic") -and $failure.Contains("stderr diagnostic")) "WIM query failures must expose exit code and both output streams."

$imageInfoType = $mainFormType.GetNestedType("WimImageIndexInfo", [System.Reflection.BindingFlags]::NonPublic)
Assert-True ($null -ne $imageInfoType) "WIM image index model was not found."
$selectedImage = [Activator]::CreateInstance($imageInfoType, $true)
$selectedImage.Index = 3
$selectedImage.Name = "Captured Newest"
$validArgs = [object[]]@($true, "C:\images.wim", "c:\IMAGES.WIM", $selectedImage, $false, $null)
$isValid = $resolveIndexMethod.Invoke($null, $validArgs)
Assert-True ($isValid) "A selected index from the current source should be accepted."
Assert-True ($validArgs[5] -eq "3") "The command value should contain only the numeric index."

$staleArgs = [object[]]@($true, "C:\old.wim", "C:\new.wim", $selectedImage, $false, $null)
Assert-True (-not $resolveIndexMethod.Invoke($null, $staleArgs)) "A selection loaded from a different source must be rejected."
$missingArgs = [object[]]@($false, "C:\images.wim", "C:\images.wim", $selectedImage, $false, $null)
Assert-True (-not $resolveIndexMethod.Invoke($null, $missingArgs)) "A selection must be rejected until the query completes."

$allImage = [Activator]::CreateInstance($imageInfoType, $true)
$allImage.Index = 0
$allImage.Name = "All"
$allImage.IsAll = $true
$allArgs = [object[]]@($true, "C:\images.wim", "C:\images.wim", $allImage, $false, $null)
Assert-True (-not $resolveIndexMethod.Invoke($null, $allArgs)) "The all-index mode must not be accepted by single-index operations."
$allArgs = [object[]]@($true, "C:\images.wim", "C:\images.wim", $allImage, $true, $null)
Assert-True ($resolveIndexMethod.Invoke($null, $allArgs)) "The explicit all-index mode should remain available where supported."
Assert-True ($allArgs[5] -eq "all") "The all-index command value must remain explicit."

Assert-True (-not $source.Contains("txtConvIndex")) "Conversion must not use a free-form or default Index field."
Assert-True (-not $source.Contains("txtMntIdx")) "Mount must not use a free-form or default Index field."
Assert-True ($source.Contains("set /p IMG_IDX=") -and $source.Contains("if not defined IMG_IDX")) "The WinPE apply helper must require an explicit Index."
Assert-True ($source.Contains('/Get-WimInfo /WimFile:\"%SRC_WIM%\" /Index:!IMG_IDX! >nul')) "The WinPE apply helper must verify the requested Index against the source."
Assert-True (-not $source.Contains('set "IMG_IDX=1"')) "The WinPE apply helper must not default to Index 1."

Assert-True ($source.Contains("Rectangle applyWorkingArea = Screen.FromControl(this).WorkingArea;")) "The apply dialog must size itself against the current screen work area."
Assert-True ($source.Contains("int applyWidth = Math.Min(920, Math.Max(700, applyWorkingArea.Width - 40));")) "The apply dialog width must be bounded by the available work area."
Assert-True ($source.Contains("int applyHeight = Math.Min(820, Math.Max(480, applyWorkingArea.Height - 40));")) "The apply dialog height must adapt to the available work area."
Assert-True ([regex]::IsMatch($source, "Label\s+lApplyPath\s*=\s*new Label\s*\{\s*Location\s*=\s*new Point\(15,\s*88\)") -and
    [regex]::IsMatch($source, "Label\s+lBootDrv\s*=\s*new Label\s*\{\s*Location\s*=\s*new Point\(15,\s*148\)")) "The separate boot-partition selector must appear below the Windows apply path and status."
Assert-True ($source.Contains("BuildWimInfoFailure(exitCode, output, error)")) "WIM query errors must include exit code, stdout, and stderr."
Assert-True ($source.Contains("bReloadImages.Click += (s2, e2) => beginImageIndexLoad();")) "The apply dialog must allow retrying the image-index query."
Assert-True ($source.Contains("if (images.Count == 0)")) "An empty image list must not be accepted."
Assert-True ($source.Contains("if (detail == null)")) "Image details must not fall back to a different Index."

Write-Output "Windows 11 answer-file and WIM Index selection tests passed."
