param(
    [Parameter(Mandatory = $true)]
    [string]$AssemblyPath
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
$buildMethod = $mainFormType.GetMethod("BuildAutounattendXml", $staticFlags)
$validateMethod = $mainFormType.GetMethod("ValidateAutounattendXml", $staticFlags)
$partitionMethod = $mainFormType.GetMethod("BuildAutounattendPartitionXml", $staticFlags)
$secretMethod = $mainFormType.GetMethod("HasAutounattendPlaintextSecrets", $staticFlags)
$protectMethod = $mainFormType.GetMethod("ProtectLocalPathContent", $staticFlags)
$unprotectMethod = $mainFormType.GetMethod("UnprotectLocalPathContent", $staticFlags)
$writeMethod = $mainFormType.GetMethod("WriteAnswerFileWithBackup", $staticFlags)
$wizardBuildMethod = $mainFormType.GetMethod("BuildAutounattendWizardXml", $staticFlags)

foreach ($method in @($buildMethod, $validateMethod, $partitionMethod, $secretMethod, $protectMethod, $unprotectMethod, $writeMethod, $wizardBuildMethod)) {
    Assert-True ($null -ne $method) "Required answer-file helper was not found."
}

$baseArgs = [object[]]@("en-US", $true, "A&B", "P<&", "AAAAA&BBBB-CCCCC-DDDDD-EEEEE", $true, 0, 0, $false, "D:\Drivers & Tools", $false, "amd64", $false, $false, $false)
$xml = [string]$buildMethod.Invoke($null, $baseArgs)
$validated = [string]$validateMethod.Invoke($null, [object[]]@($xml))
$document = New-Object System.Xml.XmlDocument
$document.XmlResolver = $null
$document.LoadXml($validated)
Assert-True ($xml.Contains("A&amp;B") -and $xml.Contains("P&lt;&amp;")) "Generated user/password values must be XML-escaped."
Assert-True ($xml.Contains("D:\Drivers &amp; Tools")) "Generated driver paths must be XML-escaped."
Assert-True ([bool]$secretMethod.Invoke($null, [object[]]@($xml))) "Generated plaintext secrets must be detected."

$uefiArgs = [object[]]@("ko-KR", $false, "User", "", "", $false, 1, 4, $true, "", $false, "amd64", $false, $false, $false)
$uefiXml = [string]$buildMethod.Invoke($null, $uefiArgs)
$null = $validateMethod.Invoke($null, [object[]]@($uefiXml))
Assert-True ($uefiXml.Contains("<Type>EFI</Type>") -and $uefiXml.Contains("<Type>MSR</Type>")) "UEFI template must include EFI and MSR partitions."
Assert-True ($uefiXml.Contains("<DiskID>4</DiskID>") -and $uefiXml.Contains("<WillWipeDisk>true</WillWipeDisk>")) "UEFI template must target the selected disk and explicitly mark the wipe."

$biosXml = [string]$buildMethod.Invoke($null, [object[]]@("", $false, "User", "", "", $false, 2, 2, $true, "", $false, "x86", $false, $false, $false))
$null = $validateMethod.Invoke($null, [object[]]@($biosXml))
Assert-True ($biosXml.Contains("<Active>true</Active>") -and $biosXml.Contains("<Format>NTFS</Format>")) "BIOS/MBR template must create an active NTFS system partition."
$noTemplateXml = [string]$buildMethod.Invoke($null, [object[]]@("", $false, "User", "", "", $false, 0, 0, $false, "", $false, "amd64", $false, $false, $false))
Assert-True (-not $noTemplateXml.Contains("<DiskConfiguration>")) "The default must not emit partitioning instructions."

$wizardPersonal = [string]$wizardBuildMethod.Invoke($null, [object[]]@("ko-KR", $true, "User", "", "", $false, 0, 0, $false, "", $false, "amd64", $false, $false, $false))
$null = $validateMethod.Invoke($null, [object[]]@($wizardPersonal))
Assert-True (-not $wizardPersonal.Contains("<DiskConfiguration>")) "The wizard default must not emit disk partitioning."
Assert-True (-not $wizardPersonal.Contains("BypassTPMCheck") -and -not $wizardPersonal.Contains("BypassRAMCheck") -and -not $wizardPersonal.Contains("BypassSecureBootCheck")) "The wizard default must keep LabConfig bypasses off."

$wizardUefi = [string]$wizardBuildMethod.Invoke($null, [object[]]@("en-US", $false, "", "", "", $false, 1, 7, $true, "", $false, "amd64", $true, $true, $false))
$null = $validateMethod.Invoke($null, [object[]]@($wizardUefi))
Assert-True ($wizardUefi.Contains("<DiskID>7</DiskID>") -and $wizardUefi.Contains("<WillWipeDisk>true</WillWipeDisk>")) "Wizard UEFI selection must emit the selected disk and explicit wipe."
Assert-True ($wizardUefi.Contains("BypassTPMCheck") -and $wizardUefi.Contains("BypassRAMCheck") -and -not $wizardUefi.Contains("BypassSecureBootCheck")) "Wizard bypass selection must emit only explicitly selected checks."

$allPassesXml = @"
<unattend xmlns="urn:schemas-microsoft-com:unattend">
  <settings pass="windowsPE" />
  <settings pass="offlineServicing" />
  <settings pass="specialize" />
  <settings pass="oobeSystem" />
</unattend>
"@
$null = $validateMethod.Invoke($null, [object[]]@($allPassesXml))

$invalidPass = $allPassesXml.Replace("offlineServicing", "unsupportedPass")
$rejectedPass = $false
try { $null = $validateMethod.Invoke($null, [object[]]@($invalidPass)) }
catch {
    $caught = $_.Exception
    while ($null -ne $caught.InnerException) { $caught = $caught.InnerException }
    $rejectedPass = ($caught -is [System.Xml.XmlException] -and $caught.Message.Contains("recognized execution pass"))
}
Assert-True $rejectedPass "Unknown execution passes must be rejected."

$malformedXml = "<unattend xmlns='urn:schemas-microsoft-com:unattend'>`n  <settings pass='windowsPE'>"
$lineLocationReported = $false
try { $null = $validateMethod.Invoke($null, [object[]]@($malformedXml)) }
catch {
    $caught = $_.Exception
    while ($null -ne $caught.InnerException) { $caught = $caught.InnerException }
    $lineLocationReported = ($caught -is [System.Xml.XmlException] -and $caught.LineNumber -ge 2 -and $caught.LinePosition -gt 0)
}
Assert-True $lineLocationReported "Malformed XML must report a source line and column."

$missingPassXml = "<unattend xmlns='urn:schemas-microsoft-com:unattend'>`n  <settings />`n</unattend>"
$schemaLocationReported = $false
try { $null = $validateMethod.Invoke($null, [object[]]@($missingPassXml)) }
catch {
    $caught = $_.Exception
    while ($null -ne $caught.InnerException) { $caught = $caught.InnerException }
    $schemaLocationReported = ($caught -is [System.Xml.Schema.XmlSchemaException] -and $caught.LineNumber -ge 2 -and $caught.LinePosition -gt 0)
}
Assert-True $schemaLocationReported "Schema validation errors must report a source line and column."

$secret = "encrypted profile secret"
$protected = [string]$protectMethod.Invoke($null, [object[]]@($secret))
Assert-True ($protected -ne $secret) "Profile secrets must not be stored as plaintext."
Assert-True ([string]$unprotectMethod.Invoke($null, [object[]]@($protected)) -eq $secret) "Profile secret protection must round-trip for the current user."

$fixtureDirectory = Join-Path $env:TEMP ("WimSplitterAnswerFile-" + [Guid]::NewGuid().ToString("N"))
[System.IO.Directory]::CreateDirectory($fixtureDirectory) | Out-Null
try {
    $targetPath = Join-Path $fixtureDirectory "autounattend.xml"
    [System.IO.File]::WriteAllText($targetPath, "previous fixture")
    $writeArgs = New-Object object[] 2
    $writeArgs[0] = [string]$targetPath
    $writeArgs[1] = [string]$xml
    $backupPath = [string]$writeMethod.Invoke($null, $writeArgs)
    Assert-True ([System.IO.File]::ReadAllText($targetPath) -eq $xml) "Atomic answer-file replacement must write the new XML."
    Assert-True (-not [string]::IsNullOrWhiteSpace($backupPath) -and [System.IO.File]::ReadAllText($backupPath) -eq "previous fixture") "Replacing an answer file must preserve the previous content in a backup."
}
finally {
    [System.IO.Directory]::Delete($fixtureDirectory, $true)
}

Write-Output "Autounattend generation, validation, profile-secret, and backup fixtures passed."
