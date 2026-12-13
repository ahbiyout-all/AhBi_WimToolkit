param(
    [string]$AssemblyPath = (Join-Path $PSScriptRoot "..\dist\split_wim_gui-v1.19.9.exe")
)

$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

$sourcePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\WimSplitter-v5.cs"))
$source = [System.IO.File]::ReadAllText($sourcePath, (New-Object System.Text.UTF8Encoding($false, $true)))
Assert-True ($source.Contains("private static void PrepareResponsiveForm(Form form)") -and
    $source.Contains("private static void AdjustWrappedLabels(Control parent)")) "Shared responsive layout helpers were not found."
Assert-True ($source.Contains("form.AutoScroll = true") -and
    $source.Contains("form.MaximumSize = new Size(availableWidth, availableHeight)")) "Custom dialogs must remain within the display work area and scroll when constrained."
Assert-True ($source.Contains("form.FormBorderStyle = FormBorderStyle.Sizable") -and
    $source.Contains("form.MaximizeBox = true")) "Fixed dialogs must be resizable."
Assert-True ($source.Contains("page.AutoScroll = true") -and
    $source.Contains("page.AutoScrollMinSize = new Size(right + 16, bottom + 16)")) "Main tab pages must expose overflow through scrolling."
Assert-True ($source.Contains("if (ClientSize.Width < 680)") -and
    $source.Contains("headerPanel.Height = 70")) "The main header must reflow at narrow window widths."
Assert-True ($source.Contains("private void InitializeMainFooter()") -and
    $source.Contains("Dock = DockStyle.Bottom") -and
    $source.Contains("this.Controls.Add(mainFooterPanel)") -and
    $source.Contains("private static void LayoutMainFooter(Panel footer, Label identity, params LinkLabel[] links)")) `
    "A shared, responsive footer must remain outside the tab pages."
Assert-True ($source.Contains("https://github.com/AhBiYout-all") -and
    $source.Contains("https://ahbiyoutvibe.blogspot.com/") -and
    $source.Contains("https://www.cisnet.co.kr") -and
    $source.Contains("ProcessStartInfo { FileName = target.AbsoluteUri, UseShellExecute = true }") -and
    $source.Contains("target.Scheme != Uri.UriSchemeHttps")) `
    "Footer links must use the requested HTTPS destinations with shell-launch restrictions."
$companyName = [regex]::Unescape("\u0028\uC8FC\u0029\uCCAD\uC6B4\uC815\uBCF4\uC2DC\uC2A4\uD15C")
$footerDeveloper = [regex]::Unescape("\uAC1C\uBC1C\uC790")
$footerCopyright = [regex]::Unescape("\uC800\uC791\uAD8C")
$footerCompany = [regex]::Unescape("\uC18C\uC18D\uD68C\uC0AC")
Assert-True ($source.Contains("Developer: AhBiYout") -and
    $source.Contains("Copyright: AhBiYout") -and
    $source.Contains("Company: " + $companyName) -and
    $source.Contains($footerDeveloper + ": AhBiYout") -and
    $source.Contains($footerCopyright + ": AhBiYout") -and
    $source.Contains($footerCompany + ": " + $companyName) -and
    $source.Contains("private void ApplyMainFooterLanguage()")) `
    "The footer must retain the exact requested identity in both languages."
Assert-True ($source.Contains("AccessibleRole = AccessibleRole.Link") -and
    $source.Contains("AccessibleDescription = url") -and
    $source.Contains("TabStop = true") -and
    $source.Contains("private void ApplyMainFooterTheme()") -and
    $source.Contains("SystemInformation.HighContrast")) `
    "Footer links need keyboard/accessibility metadata and a high-contrast-aware theme."
Assert-True (-not $source.Contains("Label lblFooter =")) `
    "Per-tab footer labels must be removed so the shared footer is the only one."
Assert-True ($source.Contains("int minimumWindowWidth = isWinPe ? 680 : 820") -and
    $source.Contains("Math.Min(isWinPe ? 560 : 580, availableHeight)")) "WinPE should keep a compact main-window size within the work area."
Assert-True ($source.Contains("DrawMode = TabDrawMode.OwnerDrawFixed") -and
    $source.Contains("SizeMode = TabSizeMode.Normal") -and
    $source.Contains("Multiline = false") -and
    $source.Contains("TextFormatFlags.EndEllipsis") -and
    $source.Contains("SystemInformation.HighContrast") -and
    $source.Contains("OnSystemColorsChanged(EventArgs e)")) `
    "The main tab renderer must preserve single-row native scrolling and use ellipsis, system high-contrast colors, and explicit owner drawing."

$resolvedAssemblyPath = [System.IO.Path]::GetFullPath($AssemblyPath)
if (-not (Test-Path -LiteralPath $resolvedAssemblyPath -PathType Leaf)) {
    throw "Application assembly not found: $resolvedAssemblyPath"
}

Add-Type -AssemblyName System.Windows.Forms
$assembly = [System.Reflection.Assembly]::LoadFrom($resolvedAssemblyPath)
$mainFormType = $assembly.GetType("WimSplitterApp.MainForm", $true)
$privateStatic = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static
$privateInstance = [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$paletteInstance = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance
$paletteType = $mainFormType.GetNestedType("MainTabPalette", [System.Reflection.BindingFlags]::NonPublic)
$paletteMethod = $mainFormType.GetMethod("GetMainTabPalette", $privateStatic)
$drawTabMethod = $mainFormType.GetMethod("DrawMainTabItem", $privateStatic)
Assert-True ($null -ne $paletteType -and $null -ne $paletteMethod -and $null -ne $drawTabMethod) `
    "The main tab's shared color and rendering policy could not be loaded."
$footerLayoutMethod = $mainFormType.GetMethod("LayoutMainFooter", $privateStatic)
$footerLanguageMethod = $mainFormType.GetMethod("SetMainFooterLanguage", $privateStatic)
Assert-True ($null -ne $footerLayoutMethod -and $null -ne $footerLanguageMethod) `
    "The shared footer layout and localization helpers could not be loaded."
$footerPanel = [System.Windows.Forms.Panel]::new()
$footerIdentity = [System.Windows.Forms.Label]::new()
$footerLinks = @(
    [System.Windows.Forms.LinkLabel]::new(),
    [System.Windows.Forms.LinkLabel]::new(),
    [System.Windows.Forms.LinkLabel]::new()
)
$footerUrls = @(
    "https://github.com/AhBiYout-all",
    "https://ahbiyoutvibe.blogspot.com/",
    "https://www.cisnet.co.kr"
)
$footerCaptions = @("GitHub repository", "Official Google blog", "Affiliation website")
$footerIdentity.Text = "Developer: AhBiYout  |  Copyright: AhBiYout  |  Company: " + $companyName
for ($i = 0; $i -lt $footerLinks.Count; $i++) {
    $footerLanguageMethod.Invoke($null, [object[]]@($footerLinks[$i], $footerCaptions[$i], $footerUrls[$i]))
    $footerPanel.Controls.Add($footerLinks[$i])
    Assert-True ($footerLinks[$i].AccessibleDescription -eq $footerUrls[$i] -and
        $footerLinks[$i].AccessibleName.Contains($footerUrls[$i])) `
        "Each footer link must expose its exact destination to assistive technology."
}
$footerPanel.Controls.Add($footerIdentity)
foreach ($width in @(360, 560, 820)) {
    $footerPanel.Size = [System.Drawing.Size]::new($width, 54)
    $footerLayoutMethod.Invoke($null, [object[]]@($footerPanel, $footerIdentity, [System.Windows.Forms.LinkLabel[]]$footerLinks))
    $availableWidth = $footerPanel.ClientSize.Width
    Assert-True ($footerIdentity.Left -ge 8 -and $footerIdentity.Right -le ($availableWidth - 8) -and
        $footerIdentity.Bottom -lt $footerPanel.ClientSize.Height) `
        "Footer identity must remain within the panel at width $width."
    for ($i = 0; $i -lt $footerLinks.Count; $i++) {
        $link = $footerLinks[$i]
        Assert-True ($link.Left -ge 8 -and $link.Right -le ($availableWidth - 8) -and
            $link.Top -ge $footerIdentity.Bottom -and $link.Bottom -le $footerPanel.ClientSize.Height - 3) `
            "Footer link $i must wrap within the panel at width $width."
        Assert-True (([System.Windows.Forms.TextRenderer]::MeasureText($link.Text, $link.Font).Width + 8) -le $availableWidth) `
            "Footer link $i text must fit without clipping at width $width."
        Assert-True ($link.Text -eq $footerUrls[$i] -or $link.Text -eq ($footerCaptions[$i] + ": " + $footerUrls[$i])) `
            "Footer link $i must show the complete URL without clipping at width $width."
        for ($j = 0; $j -lt $i; $j++) {
            Assert-True (-not $link.Bounds.IntersectsWith($footerLinks[$j].Bounds)) `
                "Footer links must not overlap at width $width."
        }
    }
    Assert-True ($footerPanel.Height -le 120) "Footer should remain a compact two-line layout at width $width."
}
$koreanGithubCaption = "GitHub " + [regex]::Unescape("\uC800\uC7A5\uC18C")
$footerLanguageMethod.Invoke($null, [object[]]@($footerLinks[0], $koreanGithubCaption, $footerUrls[0]))
$footerLayoutMethod.Invoke($null, [object[]]@($footerPanel, $footerIdentity, [System.Windows.Forms.LinkLabel[]]$footerLinks))
Assert-True ($footerLinks[0].Text -eq ($koreanGithubCaption + ": " + $footerUrls[0]) -and
    $footerLinks[0].AccessibleDescription -eq $footerUrls[0]) `
    "Korean localization must retain the link target."
$footerPanel.Dispose()
$backColorField = $paletteType.GetField("BackColor", $paletteInstance)
$foreColorField = $paletteType.GetField("ForeColor", $paletteInstance)
$borderColorField = $paletteType.GetField("BorderColor", $paletteInstance)

function Get-RelativeLuminance {
    param([System.Drawing.Color]$Color)
    $channels = @($Color.R, $Color.G, $Color.B)
    $linear = foreach ($channel in $channels) {
        $value = $channel / 255.0
        if ($value -le 0.04045) { $value / 12.92 } else { [Math]::Pow(($value + 0.055) / 1.055, 2.4) }
    }
    return (0.2126 * $linear[0]) + (0.7152 * $linear[1]) + (0.0722 * $linear[2])
}

function Get-ContrastRatio {
    param([System.Drawing.Color]$Foreground, [System.Drawing.Color]$Background)
    $l1 = Get-RelativeLuminance $Foreground
    $l2 = Get-RelativeLuminance $Background
    $lighter = [Math]::Max($l1, $l2)
    $darker = [Math]::Min($l1, $l2)
    return ($lighter + 0.05) / ($darker + 0.05)
}

foreach ($dark in @($false, $true)) {
    foreach ($selected in @($false, $true)) {
        $seenColors = New-Object System.Collections.Generic.HashSet[int]
        for ($tabIndex = 0; $tabIndex -lt 6; $tabIndex++) {
            $palette = $paletteMethod.Invoke($null, [object[]]@($tabIndex, $selected, $dark, $false))
            $back = $backColorField.GetValue($palette)
            $fore = $foreColorField.GetValue($palette)
            $border = $borderColorField.GetValue($palette)
            Assert-True ((Get-ContrastRatio $fore $back) -ge 4.5) `
                "Tab text contrast should be at least 4.5:1 for dark=$dark selected=$selected index=$tabIndex."
            [void]$seenColors.Add($back.ToArgb())
        }
        Assert-True ($seenColors.Count -eq 6) "Adjacent tabs should retain subtle but distinct background tints."
    }
    $selectedPalette = $paletteMethod.Invoke($null, [object[]]@(0, $true, $dark, $false))
    $unselectedPalette = $paletteMethod.Invoke($null, [object[]]@(0, $false, $dark, $false))
    Assert-True ($backColorField.GetValue($selectedPalette).ToArgb() -ne $backColorField.GetValue($unselectedPalette).ToArgb() -and
        $borderColorField.GetValue($selectedPalette).ToArgb() -ne $borderColorField.GetValue($unselectedPalette).ToArgb()) `
        "Selected and unselected tabs must have visibly different surfaces and borders."
}

$hcSelected = $paletteMethod.Invoke($null, [object[]]@(0, $true, $false, $true))
$hcUnselected = $paletteMethod.Invoke($null, [object[]]@(0, $false, $true, $true))
Assert-True ($backColorField.GetValue($hcSelected).ToArgb() -eq [System.Drawing.SystemColors]::Highlight.ToArgb() -and
    $foreColorField.GetValue($hcSelected).ToArgb() -eq [System.Drawing.SystemColors]::HighlightText.ToArgb() -and
    $backColorField.GetValue($hcUnselected).ToArgb() -eq [System.Drawing.SystemColors]::Control.ToArgb() -and
    $foreColorField.GetValue($hcUnselected).ToArgb() -eq [System.Drawing.SystemColors]::ControlText.ToArgb()) `
    "High-contrast mode must use Windows system colors rather than pastel overrides."

$renderBitmap = New-Object System.Drawing.Bitmap(220, 40)
$renderGraphics = [System.Drawing.Graphics]::FromImage($renderBitmap)
$renderFont = [System.Drawing.Font]::new("Segoe UI", 9)
$renderRectangle = [System.Drawing.Rectangle]::new(0, 0, 220, 40)
try {
    foreach ($dark in @($false, $true)) {
        foreach ($selected in @($false, $true)) {
            $renderGraphics.Clear([System.Drawing.Color]::White)
            $drawTabArguments = [object[]]@(
                $renderGraphics, $renderRectangle,
                "WIM/ESD 이미지 분할", $renderFont, $selected, $true, 0, $dark, $false)
            $drawTabMethod.Invoke($null, $drawTabArguments)
            $palette = $paletteMethod.Invoke($null, [object[]]@(0, $selected, $dark, $false))
            Assert-True ($renderBitmap.GetPixel(2, 2).ToArgb() -eq $backColorField.GetValue($palette).ToArgb()) `
                "The actual tab drawing path must paint the selected/unselected surface."
            $hasForegroundPixels = $false
            for ($y = 8; $y -lt 30 -and -not $hasForegroundPixels; $y++) {
                for ($x = 20; $x -lt 200; $x++) {
                    if ($renderBitmap.GetPixel($x, $y).ToArgb() -ne $backColorField.GetValue($palette).ToArgb()) {
                        $hasForegroundPixels = $true
                        break
                    }
                }
            }
            Assert-True $hasForegroundPixels "Rendered tab text/focus should remain visible over its background."
        }
    }
} finally {
    $renderFont.Dispose()
    $renderGraphics.Dispose()
    $renderBitmap.Dispose()
}

$focusBitmap = New-Object System.Drawing.Bitmap(220, 40)
$plainBitmap = New-Object System.Drawing.Bitmap(220, 40)
$focusGraphics = [System.Drawing.Graphics]::FromImage($focusBitmap)
$plainGraphics = [System.Drawing.Graphics]::FromImage($plainBitmap)
$focusFont = [System.Drawing.Font]::new("Segoe UI", 9)
try {
    $focusArguments = [object[]]@(
        $focusGraphics, $renderRectangle, "Split WIM/ESD", $focusFont, $true, $true, 0, $false, $false)
    $drawTabMethod.Invoke($null, $focusArguments)
    $plainArguments = [object[]]@(
        $plainGraphics, $renderRectangle, "Split WIM/ESD", $focusFont, $true, $false, 0, $false, $false)
    $drawTabMethod.Invoke($null, $plainArguments)
    $focusPixelDifferences = 0
    for ($y = 0; $y -lt 40; $y++) {
        for ($x = 0; $x -lt 220; $x++) {
            if ($focusBitmap.GetPixel($x, $y).ToArgb() -ne $plainBitmap.GetPixel($x, $y).ToArgb()) {
                $focusPixelDifferences++
            }
        }
    }
    Assert-True ($focusPixelDifferences -gt 0) "Keyboard focus should add a visible focus indicator to the selected tab."
} finally {
    $focusFont.Dispose()
    $focusGraphics.Dispose()
    $plainGraphics.Dispose()
    $focusBitmap.Dispose()
    $plainBitmap.Dispose()
}
$prepareMethod = $mainFormType.GetMethod("PrepareResponsiveForm", $privateStatic)
Assert-True ($null -ne $prepareMethod) "The responsive dialog helper could not be loaded from the application."
$partitionLayoutMethod = $mainFormType.GetMethod("LayoutPartitionInitializationTab", $privateInstance)
$partitionLabelMeasureMethod = $mainFormType.GetMethod("MeasurePartitionInitializationLabelHeight", $privateStatic)
Assert-True ($null -ne $partitionLayoutMethod -and
    $null -ne $partitionLabelMeasureMethod -and
    $source.Contains("private static int MeasurePartitionInitializationLabelHeight")) `
    "The partition initializer must provide a measurable reflow layout."

[System.Windows.Forms.Form]$form = New-Object System.Windows.Forms.Form
$form.Size = New-Object System.Drawing.Size(360, 180)
$form.FormBorderStyle = [System.Windows.Forms.FormBorderStyle]::FixedDialog
$label = New-Object System.Windows.Forms.Label
$label.Location = New-Object System.Drawing.Point(10, 10)
$label.Size = New-Object System.Drawing.Size(110, 22)
$label.AutoSize = $false
$label.Font = New-Object System.Drawing.Font("Segoe UI", 9)
$label.Text = "설정 안내: 좁은 화면에서도 이 긴 설명이 잘리지 않고 여러 줄로 표시되어야 합니다."
$button = New-Object System.Windows.Forms.Button
$button.Location = New-Object System.Drawing.Point(10, 36)
$button.Size = New-Object System.Drawing.Size(110, 28)
$button.Text = "확인"
$form.Controls.Add($label)
$form.Controls.Add($button)

$originalLabelHeight = $label.Height
$originalButtonTop = $button.Top
$invokeArguments = New-Object object[] 1
$invokeArguments[0] = $form
$prepareMethod.Invoke($null, $invokeArguments)

Assert-True ($label.Height -gt $originalLabelHeight) "A long Korean label should grow to fit wrapped text."
Assert-True ($button.Top -gt $originalButtonTop -and $button.Top -ge $label.Bottom) "Controls below an expanded label should move down without overlap."
Assert-True ($form.FormBorderStyle -eq [System.Windows.Forms.FormBorderStyle]::Sizable) "Fixed dialogs should become resizable."
Assert-True ($form.AutoScroll) "Dialogs should allow scrolling when their content exceeds the viewport."
Assert-True ($form.AutoScrollMinSize.Height -ge ($button.Bottom + 16)) "The full lower action control should remain reachable by scrolling."
$form.Dispose()

$initializer = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
$smallTab = New-Object System.Windows.Forms.TabPage
$smallTab.ClientSize = New-Object System.Drawing.Size(320, 280)
$smallTab.AutoScroll = $true
$panel = New-Object System.Windows.Forms.Panel
$smallTab.Controls.Add($panel)
$layoutControls = @{
    partitionInitPanel = $panel
    tabPartitionInit = $smallTab
    lblPartitionInitStep1 = (New-Object System.Windows.Forms.Label)
    lblPartitionInitStep2 = (New-Object System.Windows.Forms.Label)
    lblPartitionInitStep3 = (New-Object System.Windows.Forms.Label)
    lblPartitionInitStep4 = (New-Object System.Windows.Forms.Label)
    lblPartitionInitStep5 = (New-Object System.Windows.Forms.Label)
    lblPartitionInitIntro = (New-Object System.Windows.Forms.Label)
    lblPartitionInitDisk = (New-Object System.Windows.Forms.Label)
    cmbPartitionInitDisk = (New-Object System.Windows.Forms.ComboBox)
    btnPartitionInitRefresh = (New-Object System.Windows.Forms.Button)
    lblPartitionInitStatus = (New-Object System.Windows.Forms.Label)
    chkPartitionInitAllowExternal = (New-Object System.Windows.Forms.CheckBox)
    btnPartitionInitReturn = (New-Object System.Windows.Forms.Button)
    lblPartitionInitLayout = (New-Object System.Windows.Forms.Label)
    cmbPartitionInitLayout = (New-Object System.Windows.Forms.ComboBox)
    lblPartitionInitTargetNumber = (New-Object System.Windows.Forms.Label)
    cmbPartitionInitTargetNumber = (New-Object System.Windows.Forms.ComboBox)
    lblPartitionInitSystemSize = (New-Object System.Windows.Forms.Label)
    lblPartitionInitSizeNote = (New-Object System.Windows.Forms.Label)
    lblPartitionInitConfirmPrompt = (New-Object System.Windows.Forms.Label)
    btnPartitionInitExecute = (New-Object System.Windows.Forms.Button)
    linkPartitionInitDocs = (New-Object System.Windows.Forms.LinkLabel)
    lblPartitionInitLog = (New-Object System.Windows.Forms.Label)
    txtPartitionInitLog = (New-Object System.Windows.Forms.TextBox)
}
$layoutTexts = @{
    lblPartitionInitStep1 = "1. Select target disk"
    lblPartitionInitStep2 = "2. External disk opt-in"
    lblPartitionInitStep3 = "3. Choose partition layout"
    lblPartitionInitStep4 = "4. Confirm and initialize"
    lblPartitionInitStep5 = "5. Result and log"
    lblPartitionInitIntro = "Warning: Existing partitions will be removed and data may become inaccessible. This is not a secure erase."
    lblPartitionInitDisk = "Disk:"
    lblPartitionInitStatus = "Disk 4 | A long synthetic USB disk model | 7.5 GB | USB | GPT | ONLINE | HEALTHY | EXTERNAL`r`nBlocked: opt-in required or eligible after opt-in."
    chkPartitionInitAllowExternal = "Allow verified external/USB disk (off by default)"
    btnPartitionInitReturn = "Return to WIM Apply (select target partitions again)"
    lblPartitionInitLayout = "Preset:"
    lblPartitionInitTargetNumber = "Target disk number:"
    lblPartitionInitSystemSize = "Boot/system partition size (MB):"
    lblPartitionInitSizeNote = "UEFI/GPT · FAT32 ESP + unformatted 16 MB MSR + NTFS Windows (remaining space). ESP: Microsoft minimum 200 MB / tool recommendation 500 MB. No WinRE/recovery partition is created."
    lblPartitionInitConfirmPrompt = "Review the exact disk, model, capacity, partition structure, and data-loss warning in the final confirmation."
    linkPartitionInitDocs = "Microsoft layout guide: UEFI/GPT | BIOS/MBR"
    lblPartitionInitLog = "Operation result:"
}
$returnAvailableField = $mainFormType.GetField("partitionInitReturnAvailable", $privateInstance)
Assert-True ($null -ne $returnAvailableField) "The initializer return-action state field was not found."
$returnAvailableField.SetValue($initializer, $true)
foreach ($entry in $layoutControls.GetEnumerator()) {
    $field = $mainFormType.GetField($entry.Key, $privateInstance)
    Assert-True ($null -ne $field) "Partition layout field '$($entry.Key)' was not found."
    $field.SetValue($initializer, $entry.Value)
    if ($entry.Key -notin @("partitionInitPanel", "tabPartitionInit") -and $entry.Value -is [System.Windows.Forms.Control]) {
        $panel.Controls.Add($entry.Value)
        if ($layoutTexts.ContainsKey($entry.Key)) { $entry.Value.Text = $layoutTexts[$entry.Key] }
    }
}
$layoutControls.chkPartitionInitAllowExternal.Visible = $true
$invokeLayoutArguments = New-Object object[] 0
$partitionLayoutMethod.Invoke($initializer, $invokeLayoutArguments)
Assert-True ($smallTab.AutoScroll -and $smallTab.AutoScrollMinSize.Height -gt $smallTab.ClientSize.Height -and
    $panel.Height -gt $smallTab.ClientSize.Height) `
    "A small viewport must expose the full initializer content through vertical scrolling."
$layoutPositionReport = @(
    "step1=$($layoutControls.lblPartitionInitStep1.Top)-$($layoutControls.lblPartitionInitStep1.Bottom)",
    "intro=$($layoutControls.lblPartitionInitIntro.Top)-$($layoutControls.lblPartitionInitIntro.Bottom)",
    "disk=$($layoutControls.cmbPartitionInitDisk.Top)-$($layoutControls.cmbPartitionInitDisk.Bottom)",
    "status=$($layoutControls.lblPartitionInitStatus.Top)-$($layoutControls.lblPartitionInitStatus.Bottom)",
    "step2=$($layoutControls.lblPartitionInitStep2.Top)-$($layoutControls.lblPartitionInitStep2.Bottom)",
    "external=$($layoutControls.chkPartitionInitAllowExternal.Top)-$($layoutControls.chkPartitionInitAllowExternal.Bottom)",
    "step3=$($layoutControls.lblPartitionInitStep3.Top)-$($layoutControls.lblPartitionInitStep3.Bottom)",
    "preset=$($layoutControls.cmbPartitionInitLayout.Top)-$($layoutControls.cmbPartitionInitLayout.Bottom)",
    "numberLabel=$($layoutControls.lblPartitionInitTargetNumber.Left),$($layoutControls.lblPartitionInitTargetNumber.Top)-$($layoutControls.lblPartitionInitTargetNumber.Right),$($layoutControls.lblPartitionInitTargetNumber.Bottom)",
    "number=$($layoutControls.cmbPartitionInitTargetNumber.Top)-$($layoutControls.cmbPartitionInitTargetNumber.Bottom)",
    "system=$($layoutControls.lblPartitionInitSystemSize.Top)-$($layoutControls.lblPartitionInitSystemSize.Bottom)",
    "note=$($layoutControls.lblPartitionInitSizeNote.Top)-$($layoutControls.lblPartitionInitSizeNote.Bottom)",
    "docs=$($layoutControls.linkPartitionInitDocs.Top)-$($layoutControls.linkPartitionInitDocs.Bottom)",
    "step4=$($layoutControls.lblPartitionInitStep4.Top)-$($layoutControls.lblPartitionInitStep4.Bottom)",
    "confirm=$($layoutControls.lblPartitionInitConfirmPrompt.Top)-$($layoutControls.lblPartitionInitConfirmPrompt.Bottom)",
    "execute=$($layoutControls.btnPartitionInitExecute.Top)-$($layoutControls.btnPartitionInitExecute.Bottom)",
    "step5=$($layoutControls.lblPartitionInitStep5.Top)-$($layoutControls.lblPartitionInitStep5.Bottom)",
    "logLabel=$($layoutControls.lblPartitionInitLog.Top)-$($layoutControls.lblPartitionInitLog.Bottom)",
    "log=$($layoutControls.txtPartitionInitLog.Top)-$($layoutControls.txtPartitionInitLog.Bottom)",
    "return=$($layoutControls.btnPartitionInitReturn.Top)-$($layoutControls.btnPartitionInitReturn.Bottom)",
    "panelHeight=$($panel.Height) viewport=$($smallTab.ClientSize.Height)"
) -join "; "
Assert-True ($layoutControls.lblPartitionInitStep1.Top -lt $layoutControls.lblPartitionInitIntro.Top -and
    $layoutControls.lblPartitionInitIntro.Bottom -le $layoutControls.cmbPartitionInitDisk.Top -and
    $layoutControls.cmbPartitionInitDisk.Bottom -le $layoutControls.lblPartitionInitStatus.Top -and
    $layoutControls.lblPartitionInitStatus.Bottom -le $layoutControls.lblPartitionInitStep2.Top -and
    $layoutControls.lblPartitionInitStep2.Bottom -le $layoutControls.chkPartitionInitAllowExternal.Top -and
    $layoutControls.chkPartitionInitAllowExternal.Bottom -le $layoutControls.lblPartitionInitStep3.Top -and
    $layoutControls.lblPartitionInitStep3.Bottom -le $layoutControls.cmbPartitionInitLayout.Top -and
    $layoutControls.cmbPartitionInitLayout.Bottom -le $layoutControls.lblPartitionInitTargetNumber.Top -and
    $layoutControls.lblPartitionInitTargetNumber.Right -le $layoutControls.cmbPartitionInitTargetNumber.Left -and
    [Math]::Abs($layoutControls.lblPartitionInitTargetNumber.Top - $layoutControls.cmbPartitionInitTargetNumber.Top) -le 3 -and
    $layoutControls.cmbPartitionInitTargetNumber.Bottom -le $layoutControls.lblPartitionInitSystemSize.Top -and
    $layoutControls.lblPartitionInitSystemSize.Bottom -le $layoutControls.lblPartitionInitSizeNote.Top -and
    $layoutControls.lblPartitionInitSizeNote.Bottom -le $layoutControls.linkPartitionInitDocs.Top -and
    $layoutControls.linkPartitionInitDocs.Bottom -le $layoutControls.lblPartitionInitStep4.Top -and
    $layoutControls.lblPartitionInitStep4.Bottom -le $layoutControls.lblPartitionInitConfirmPrompt.Top -and
    $layoutControls.lblPartitionInitConfirmPrompt.Bottom -le $layoutControls.btnPartitionInitExecute.Top -and
    $layoutControls.btnPartitionInitExecute.Bottom -le $layoutControls.lblPartitionInitStep5.Top -and
    $layoutControls.lblPartitionInitStep5.Bottom -le $layoutControls.lblPartitionInitLog.Top -and
    $layoutControls.lblPartitionInitLog.Bottom -le $layoutControls.txtPartitionInitLog.Top -and
    $layoutControls.txtPartitionInitLog.Bottom -le $layoutControls.btnPartitionInitReturn.Top -and
    $layoutControls.btnPartitionInitReturn.Visible -and
    $layoutControls.btnPartitionInitReturn.Bottom -le $panel.Height -and
    $layoutControls.txtPartitionInitLog.Bottom -le $panel.Height -and
    $layoutControls.txtPartitionInitLog.Bottom -gt $smallTab.ClientSize.Height) `
    "The compact viewport must lay out all six task stages in order, keep confirmation/execution controls separate, and expose results/return by scrolling. $layoutPositionReport"
Assert-True ($layoutControls.lblPartitionInitStep2.Visible -and $layoutControls.chkPartitionInitAllowExternal.Visible -and
    $layoutControls.lblPartitionInitStep2.Top -gt $layoutControls.lblPartitionInitStatus.Bottom -and
    $layoutControls.chkPartitionInitAllowExternal.Top -gt $layoutControls.lblPartitionInitStep2.Bottom) `
    "Step 2 and its unchecked external-disk opt-in must remain visible in the numbered flow even for non-external targets."
Assert-True ($layoutControls.lblPartitionInitIntro.Text.Contains("not a secure erase") -and
    $layoutControls.lblPartitionInitSizeNote.Text.Contains("Microsoft minimum") -and
    $layoutControls.lblPartitionInitSizeNote.Text.Contains("tool recommendation") -and
    $layoutControls.lblPartitionInitSizeNote.Text.Contains("No WinRE/recovery") -and
    $layoutControls.chkPartitionInitAllowExternal.Text.Contains("off by default")) `
    "Compact labels must retain the data-loss warning, official minimum vs. tool recommendation, omitted WinRE, and safe external default."
function Get-KoreanTranslationFromSource {
    param([string]$English, [switch]$Suffix)
    $pattern = if ($Suffix) {
        'T\(\s*"(?<korean>[^"]*)",\s*"[^"]*' + [regex]::Escape($English) + '"\)'
    } else {
        'T\(\s*"(?<korean>[^"]*)",\s*"' + [regex]::Escape($English) + '"\)'
    }
    $match = [regex]::Match($source, $pattern)
    if (-not $match.Success) { throw "Korean translation pair not found for: $English" }
    return $match.Groups["korean"].Value
}
$koreanLayoutTexts = @{
    lblPartitionInitStep1 = Get-KoreanTranslationFromSource "1. Select target disk"
    lblPartitionInitStep2 = Get-KoreanTranslationFromSource "2. External disk opt-in"
    lblPartitionInitStep3 = Get-KoreanTranslationFromSource "3. Choose partition layout"
    lblPartitionInitStep4 = Get-KoreanTranslationFromSource "4. Confirm and initialize"
    lblPartitionInitStep5 = Get-KoreanTranslationFromSource "5. Result and log"
    lblPartitionInitIntro = Get-KoreanTranslationFromSource "Warning: Existing partitions will be removed and data may become inaccessible. This is not a secure erase."
    lblPartitionInitStatus = "Disk 4 | USB/external | GPT | System+Windows`r`nBlocked: opt-in required. Confirm classification evidence and partition details before continuing."
    chkPartitionInitAllowExternal = Get-KoreanTranslationFromSource "Allow verified external/USB disk (off by default)"
    lblPartitionInitSizeNote = (Get-KoreanTranslationFromSource "tool recommendation 500 MB. No WinRE/recovery partition is created." -Suffix).Replace("{0}", "200")
    linkPartitionInitDocs = Get-KoreanTranslationFromSource "Microsoft layout guide: UEFI/GPT | BIOS/MBR"
}
foreach ($key in $koreanLayoutTexts.Keys) { $layoutControls[$key].Text = $koreanLayoutTexts[$key] }
$partitionLayoutMethod.Invoke($initializer, $invokeLayoutArguments)
Assert-True ($layoutControls.lblPartitionInitStep1.Top -lt $layoutControls.lblPartitionInitIntro.Top -and
    $layoutControls.lblPartitionInitIntro.Bottom -le $layoutControls.cmbPartitionInitDisk.Top -and
    $layoutControls.lblPartitionInitStatus.Bottom -le $layoutControls.lblPartitionInitStep2.Top -and
    $layoutControls.lblPartitionInitSizeNote.Bottom -le $layoutControls.linkPartitionInitDocs.Top -and
    $layoutControls.txtPartitionInitLog.Bottom -gt $smallTab.ClientSize.Height -and
    $layoutControls.lblPartitionInitStatus.Height -ge [int]$partitionLabelMeasureMethod.Invoke($null, [object[]]@(
        [System.Windows.Forms.Control]$layoutControls.lblPartitionInitStatus, $layoutControls.lblPartitionInitStatus.Width, 56))) `
    "Korean initializer labels and long blocked details must wrap without clipping and remain reachable by scrolling."
foreach ($key in $layoutTexts.Keys) { $layoutControls[$key].Text = $layoutTexts[$key] }
$partitionLayoutMethod.Invoke($initializer, $invokeLayoutArguments)
Assert-True ($layoutControls.lblPartitionInitStatus.Height -ge [int]$partitionLabelMeasureMethod.Invoke($null, [object[]]@(
        [System.Windows.Forms.Control]$layoutControls.lblPartitionInitStatus, $layoutControls.lblPartitionInitStatus.Width, 56)) -and
    -not $layoutControls.lblPartitionInitStatus.AutoEllipsis) `
    "Long selected-disk status and blocking reasons must retain their measured wrapped height instead of being ellipsized."
foreach ($control in $panel.Controls) {
    Assert-True ($control.Right -le $panel.Width) "Control '$($control.GetType().Name)' should reflow without horizontal clipping."
}
$smallTab.ClientSize = New-Object System.Drawing.Size(760, 620)
$partitionLayoutMethod.Invoke($initializer, $invokeLayoutArguments)
Assert-True ($layoutControls.txtPartitionInitLog.Bottom -le $smallTab.AutoScrollMinSize.Height -and
    $layoutControls.btnPartitionInitExecute.Left -eq 15 -and
    $layoutControls.btnPartitionInitExecute.Width -eq ($panel.Width - 30) -and
    $panel.Width -lt $smallTab.AutoScrollMinSize.Width) `
    "The final OK/Cancel confirmation is modal, while the execute control remains full-width without horizontal clipping."
Assert-True ($source.Contains("chkPartitionInitAllowExternal.Visible = true;") -and
    $source.Contains("lblPartitionInitStep2.Visible = true;") -and
    $source.Contains("bool selectedExternal = selectedChoice != null && selectedChoice.Target != null &&") -and
    $source.Contains("chkPartitionInitAllowExternal.Enabled = selectedExternal;") -and
    $source.Contains("2. External disk opt-in") -and
    $source.Contains("lblPartitionInitStep2.Text = en") -and
    $source.Contains('"Partitions none"') -and
    $source.Contains('"Structure unavailable"') -and
    $source.Contains("GetPartitionNumbersSummary(english)") -and
    $source.Contains("GetPartitionRolesSummary(english)") -and
    $source.Contains("ItemHeight = 42") -and
    $source.Contains("TextFormatFlags.WordBreak") -and
    $source.Contains("target.ClassificationEvidence.Trim()") -and
    $source.Contains("GetPartitionInitializationStatusColor") -and
    $source.Contains("SystemInformation.HighContrast ? SystemColors.WindowText") -and
    $source.Contains("highContrast || !isDarkMode ? SystemColors.Highlight") -and
    $source.Contains("highContrast ? SystemColors.Window :") -and
    $source.Contains("lblPartitionInitStep1.AccessibleName = lblPartitionInitStep1.Text") -and
    $source.Contains("Current partition numbers: {0}") -and
    $source.Contains("Physical disk to initialize") -and
    $source.Contains("Partition layout preset") -and
    $source.Contains("Physical disk number to initialize") -and
    $source.Contains("Boot or system partition size (MB)") -and
    -not $source.Contains("txtPartitionInitPreview") -and
    -not $source.Contains("lblPartitionInitPreviewLabel") -and
    $source.Contains("BuildPartitionInitializationDiskPartScript(confirmedTarget") -and
    $source.Contains("GetDiskInitializationPartitionRole") -and
    -not $source.Contains("Target disk confirmation token") -and
    -not $source.Contains("partitionInitPanel.Controls.Add(txtPartitionInitConfirm)") -and
    $source.Contains("Partition initialization result and log")) `
    "Step 2 must always be visible while external opt-in is enabled only for positively classified targets; key controls remain accessible."
$smallTab.Dispose()

$tabMethods = [regex]::Matches($source, '(?s)private void (Initialize\w+Tab)\(TabPage tab\)(?<body>.*?)(?=private (?:void|static))')
Assert-True ($tabMethods.Count -eq 6 -and $source.Contains("InitializePartitionInitializationTab(tabPartitionInit)")) `
    "Expected all six main tab initializers, including the partition initializer, in the layout fixture."
$overlaps = New-Object System.Collections.Generic.List[string]
foreach ($tabMethod in $tabMethods) {
    $body = $tabMethod.Groups["body"].Value
    $controlNames = New-Object System.Collections.Generic.HashSet[string]
    foreach ($added in [regex]::Matches($body, '\w+\.Controls\.Add\((\w+)\)')) {
        [void]$controlNames.Add($added.Groups[1].Value)
    }
    foreach ($range in [regex]::Matches($body, '\w+\.Controls\.AddRange\(new Control\[\]\s*\{([^}]*)\}\)')) {
        foreach ($nameMatch in [regex]::Matches($range.Groups[1].Value, '\b\w+\b')) {
            [void]$controlNames.Add($nameMatch.Value)
        }
    }
    $bounds = New-Object System.Collections.Generic.List[object]
    foreach ($name in $controlNames) {
        $escapedName = [regex]::Escape($name)
        $initializer = [regex]::Match($body, "(?s)\b$escapedName\s*=\s*new\s+(?<type>\w+)\s*\{(?<properties>[^{}]*)\};")
        if (-not $initializer.Success) { continue }
        if ($initializer.Groups["type"].Value -in @("Panel", "TableLayoutPanel", "FlowLayoutPanel")) { continue }
        $properties = $initializer.Groups["properties"].Value
        $location = [regex]::Match($properties, 'Location\s*=\s*new Point\((\d+),\s*(\d+)\)')
        $size = [regex]::Match($properties, 'Size\s*=\s*new Size\((\d+),\s*(\d+)\)')
        if (-not $location.Success -or -not $size.Success) { continue }
        $bounds.Add([pscustomobject]@{
            Name = $name
            Left = [int]$location.Groups[1].Value
            Top = [int]$location.Groups[2].Value
            Right = [int]$location.Groups[1].Value + [int]$size.Groups[1].Value
            Bottom = [int]$location.Groups[2].Value + [int]$size.Groups[2].Value
        })
    }
    for ($i = 0; $i -lt $bounds.Count; $i++) {
        for ($j = $i + 1; $j -lt $bounds.Count; $j++) {
            $a = $bounds[$i]
            $b = $bounds[$j]
            if ($a.Left -lt $b.Right -and $a.Right -gt $b.Left -and
                $a.Top -lt $b.Bottom -and $a.Bottom -gt $b.Top) {
                $overlaps.Add("$($tabMethod.Groups[1].Value): $($a.Name) overlaps $($b.Name)")
            }
        }
    }
}
Assert-True ($overlaps.Count -eq 0) ("Fixed-coordinate main-tab controls overlap:`n" + ($overlaps -join "`n"))

Write-Output "Tab rendering/contrast, responsive layout, Korean wrapping, control spacing, and tab-scroll fixtures passed."
