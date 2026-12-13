$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

$sourcePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"))
$source = [System.IO.File]::ReadAllText($sourcePath, (New-Object System.Text.UTF8Encoding($false, $true)))
$start = $source.IndexOf("private void ShowAutounattendAdvancedEditor", [System.StringComparison]::Ordinal)
$end = $source.IndexOf("private void EnsureAnswerProfiles", $start, [System.StringComparison]::Ordinal)
Assert-True ($start -ge 0 -and $end -gt $start) "Answer-file generator method boundaries were not found."
$method = $source.Substring($start, $end - $start)

Assert-True ($source.Contains("private void ShowAutounattendWizard") -and
    $source.Contains("Open advanced XML editor")) "The setup wizard and advanced-editor escape route must exist."
Assert-True ($source.Contains("1. Choose installation type") -and
    $source.Contains("2. Basic setup") -and
    $source.Contains("3. Optional disk template") -and
    $source.Contains("4. Optional Windows 11 hardware-check bypass") -and
    $source.Contains("5. Summary, validation, and save")) "The wizard must expose all five setup stages."
Assert-True ($source.Contains("None (recommended):") -and
    $source.Contains("Disk number:") -and
    $source.Contains("Delete existing partitions:")) "Wizard step 3 must keep persistent Korean and English disk explanations."
Assert-True ([regex]::IsMatch($source, "CheckBox\s+wipeDisk\s*=.*Checked\s*=\s*false", [System.Text.RegularExpressions.RegexOptions]::Singleline)) "The wizard partition-delete option must default off."

Assert-True ($method.Contains("Screen.FromControl(this).WorkingArea")) "The generator must size itself against the current display work area."
Assert-True ($method.Contains("generatorWorkingArea.Width - 40") -and $method.Contains("generatorWorkingArea.Height - 40")) "The initial dialog size must remain within the display work area."
Assert-True ($method.Contains("Math.Min(1100, generatorWidth)") -and $method.Contains("Math.Min(760, generatorHeight)")) "The minimum size must adapt for smaller displays."
Assert-True ($method.Contains("options.AutoScrollMinSize = new Size(1030, 375)")) "Narrow displays must keep the full option layout reachable through scrolling."
Assert-True ($method.Contains("WrapContents = true")) "Bottom action buttons must wrap instead of exceeding the window."
Assert-True ($method.Contains("AutoSize = true") -and $method.Contains("AutoSizeMode = AutoSizeMode.GrowAndShrink")) "The action row must grow to fit wrapped buttons."
Assert-True ($method.Contains("ScrollBars = ScrollBars.Vertical, WordWrap = true")) "The XML editor must wrap long lines and retain vertical scrolling."
Assert-True ([regex]::IsMatch($method, "keyLabel\s*=\s*new Label\s*\{[\s\S]*?Location\s*=\s*new Point\(342,\s*84\)[\s\S]*?Size\s*=\s*new Size\(125,\s*28\)[\s\S]*?AutoEllipsis\s*=\s*false")) "The product-key description must have enough width/height and must not ellipsize."
Assert-True ($method.Contains("TextBox tProductKey = new TextBox { Location = new Point(470, 85), Size = new Size(165, 23)") -and
    [regex]::IsMatch($method, "secretNotice\s*=\s*new Label\s*\{[\s\S]*?Location\s*=\s*new Point\(645,\s*84\)[\s\S]*?Size\s*=\s*new Size\(350,\s*28\)") -and
    $method.Contains("targetLabel = new Label { Location = new Point(12, 119)") -and
    $method.Contains("TextBox tDriverPath = new TextBox { Location = new Point(597, 116), Size = new Size(300, 23)") ) "The product-key/secret row must end above the target and driver-path row without overlap."
Assert-True ($method.Contains("editorLayout.Controls.Add(options, 0, 0)") -and
    $method.Contains("editorLayout.Controls.Add(txtXml, 0, 1)") -and
    $method.Contains("editorLayout.Controls.Add(passStatus, 0, 2)") -and
    $method.Contains("editorLayout.Controls.Add(buttons, 0, 3)")) "Options, editor, status and actions must occupy separate layout rows."

$boundsPattern = 'Location\s*=\s*new Point\((\d+),\s*\d+\),\s*Size\s*=\s*new Size\((\d+),'
$maximumRight = 0
foreach ($match in [regex]::Matches($method, $boundsPattern)) {
    $right = [int]$match.Groups[1].Value + [int]$match.Groups[2].Value
    if ($right -gt $maximumRight) { $maximumRight = $right }
}
Assert-True ($maximumRight -le 1030) "An option control exceeds the scrollable option layout ($maximumRight px)."

Assert-True ($method.Contains("File.ReadAllText(appAutounattendPath, Encoding.UTF8)") -and
    $source.Contains("new UTF8Encoding(false)")) "Answer-file load and save must preserve UTF-8 encoding."
Assert-True ($source.Contains("if (!ConfirmAutounattendDiskWipe(xml") -and
    $source.Contains("if (!ConfirmLabConfigBypass(xml")) "Saving must retain the partition-wipe and LabConfig confirmations."
Assert-True ($method.Contains("ConfirmAutounattendDiskWipe(restored") -and
    $method.Contains("ConfirmLabConfigBypass(restored")) "Restoring must retain the partition-wipe and LabConfig confirmations."
Assert-True ($method.Contains("autounattend.xml") -and -not $method.Contains([string][char]0xFFFD)) "Generator strings must contain no UTF-8 replacement characters."

Write-Output "Autounattend layout, encoding, and safety-confirmation fixture passed."
