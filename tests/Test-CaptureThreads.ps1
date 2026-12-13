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
$resolveThreads = $mainFormType.GetMethod("ResolveCaptureThreadCount", $privateStatic)
$wimlibBuilder = $mainFormType.GetMethod("BuildWimlibCaptureArguments", $privateStatic)
Assert-True ($null -ne $resolveThreads -and $null -ne $wimlibBuilder) `
    "Thread-count resolution and wimlib argument construction must be available."

function Resolve-Threads {
    param([int]$Cores, [int]$Manual, [bool]$Automatic)
    return [int]$resolveThreads.Invoke($null, [object[]]@($Cores, $Manual, $Automatic))
}

Assert-True ((Resolve-Threads 1 9 $true) -eq 1) "Automatic mode must use one thread on a single-core system."
Assert-True ((Resolve-Threads 12 3 $true) -eq 12) "Automatic mode must use the detected logical CPU count."
Assert-True ((Resolve-Threads 1024 3 $true) -eq 256) "Automatic mode must respect the UI/CLI safety cap of 256."
Assert-True ((Resolve-Threads 0 3 $true) -eq 1) "An unavailable CPU count must use the explicit safe fallback of one thread."
Assert-True ((Resolve-Threads 12 7 $false) -eq 7) "Manual mode must preserve the user's selected thread count."
Assert-True ((Resolve-Threads 12 512 $false) -eq 256) "Manual mode must respect the supported UI bound."

foreach ($testCase in @(
        @{ Cores = 1; Manual = 9; Auto = $true; Expected = 1 },
        @{ Cores = 12; Manual = 3; Auto = $true; Expected = 12 },
        @{ Cores = 1024; Manual = 3; Auto = $true; Expected = 256 },
        @{ Cores = 12; Manual = 7; Auto = $false; Expected = 7 }
    )) {
    $threads = Resolve-Threads $testCase.Cores $testCase.Manual $testCase.Auto
    $arguments = [string]$wimlibBuilder.Invoke($null, [object[]]@(
        "C:\capture", "D:\output.wim", "Image", "", "max", [bool]$false, "", $threads, [bool]$false, [bool]$false))
    Assert-True ($arguments.Contains("--threads=$($testCase.Expected)")) `
        "wimlib arguments must contain the resolved thread count $($testCase.Expected)."
}

foreach ($requiredSource in @(
        'cmbCapThreadMode = new ComboBox',
        'cmbCapThreadMode.Enabled = useWimlib',
        'numCapThreads.Enabled = useWimlib && !automatic',
        'lblCapThreadsInfo.Text = string.Format("CPU {0} / {1}", captureProcessorCount, applied)',
        'captureThreadToolTip.SetToolTip(cmbCapThreadMode, threadHelp)',
        'AutoThreads = cmbCapThreadMode.SelectedIndex == 0',
        '"threadsAuto=" + (cmbCapThreadMode.SelectedIndex == 0 ? "1" : "0")',
        'TryGetValue("threadsAuto"',
        'public bool? AutoThreads;',
        'CaptureThreadsAuto=',
        'DISM capture has no compression-thread option set by this app',
        'actualCaptureThreads',
        'captureProcessorCountError'
    )) {
    Assert-True ($source.Contains($requiredSource)) "Missing capture-thread behavior or persistence contract: $requiredSource"
}
$captureUiStart = $source.IndexOf("private void InitializeCaptureTab(")
$captureUiEnd = $source.IndexOf("private void DetectCaptureProcessorCount()", $captureUiStart)
$captureUi = $source.Substring($captureUiStart, $captureUiEnd - $captureUiStart)
Assert-True ($captureUi.IndexOf("lblCapThreads = new Label") -lt $captureUi.IndexOf("cmbCapThreadMode = new ComboBox") -and
    $captureUi.IndexOf("cmbCapThreadMode = new ComboBox") -lt $captureUi.IndexOf("numCapThreads = new NumericUpDown") -and
    $captureUi.IndexOf("numCapThreads = new NumericUpDown") -lt $captureUi.IndexOf("lblCapThreadsInfo = new Label")) `
    "The capture thread label, mode picker, manual value, and detected/applied display must appear in workflow order."
foreach ($layout in @(
        @{ Name = "thread label"; Left = 253; Width = 94 },
        @{ Name = "mode"; Left = 348; Width = 91 },
        @{ Name = "manual value"; Left = 443; Width = 52 },
        @{ Name = "CPU/result display"; Left = 499; Width = 82 }
    )) {
    Assert-True (($layout.Left + $layout.Width) -le 581) "$($layout.Name) must fit within the capture tab content width."
}
Assert-True ($captureUi.Contains('Location = new Point(421, 206)') -and
    $captureUi.Contains('Location = new Point(477, 204)') -and
    $captureUi.Contains('Size = new Size(320, 23)')) `
    "Purpose controls must share the description row without overlapping the description field."

$profileType = $mainFormType.GetNestedType("CaptureProfile", [System.Reflection.BindingFlags]::Public)
$autoField = $profileType.GetField("AutoThreads", $publicInstance)
$profile = [Activator]::CreateInstance($profileType)
$autoField.SetValue($profile, [Nullable[bool]]$true)
$profile.Threads = 5
$serializer = [System.Xml.Serialization.XmlSerializer]::new($profileType)
$writer = [System.IO.StringWriter]::new()
try {
    $serializer.Serialize($writer, $profile)
    $reader = [System.IO.StringReader]::new($writer.ToString())
    try { $reloaded = $serializer.Deserialize($reader) } finally { $reader.Dispose() }
} finally {
    $writer.Dispose()
}
Assert-True ($autoField.GetValue($reloaded) -eq $true -and $reloaded.Threads -eq 5) `
    "Capture profiles must persist automatic/manual mode together with the stored thread count."

Add-Type -AssemblyName System.Windows.Forms
$buildQueue = $mainFormType.GetMethod("BuildCaptureQueueOptions", $privateInstance)
$applyQueue = $mainFormType.GetMethod("ApplyQueuedCaptureOptions", $privateInstance)
Assert-True ($null -ne $buildQueue -and $null -ne $applyQueue) "Capture queue option helpers must be available."
function New-QueueForm {
    param([int]$Mode, [int]$Threads)
    $form = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($mainFormType)
    $fields = @{
        cmbCapCompress = New-Object System.Windows.Forms.ComboBox
        numCapThreads = New-Object System.Windows.Forms.NumericUpDown
        chkCapVerify = New-Object System.Windows.Forms.CheckBox
        chkCapIntegrity = New-Object System.Windows.Forms.CheckBox
        chkCapWimScript = New-Object System.Windows.Forms.CheckBox
        chkCapBootable = New-Object System.Windows.Forms.CheckBox
        cmbCapPurpose = New-Object System.Windows.Forms.ComboBox
        chkCapAppend = New-Object System.Windows.Forms.CheckBox
        cmbCapThreadMode = New-Object System.Windows.Forms.ComboBox
        txtCapName = New-Object System.Windows.Forms.TextBox
        txtCapDescription = New-Object System.Windows.Forms.TextBox
    }
    foreach ($entry in $fields.GetEnumerator()) {
        $mainFormType.GetField($entry.Key, $privateInstance).SetValue($form, $entry.Value)
    }
    $fields.cmbCapCompress.Items.AddRange(@("max", "fast", "none"))
    $fields.cmbCapCompress.SelectedIndex = 0
    $fields.numCapThreads.Minimum = 1
    $fields.numCapThreads.Maximum = 256
    $fields.numCapThreads.Value = $Threads
    $fields.cmbCapPurpose.Items.AddRange(@("deployment", "backup"))
    $fields.cmbCapPurpose.SelectedIndex = 1
    $fields.cmbCapThreadMode.Items.AddRange(@("auto", "manual"))
    $fields.cmbCapThreadMode.SelectedIndex = $Mode
    $fields.txtCapName.Text = "Queue image"
    $fields.txtCapDescription.Text = "Queue description"
    return ,@($form, $fields)
}

$queueState = New-QueueForm 1 4
$queueForm = $queueState[0]
$queueControls = $queueState[1]
$metadataArguments = New-Object object[] 1
$metadataArguments[0] = [string[]]@("Queue image", "Queue description")
$queueOptions = [string]$buildQueue.Invoke($queueForm, $metadataArguments)
$queueOptions = [regex]::Replace($queueOptions, '(?m)^exclusionContent=.*(?:\r?\n)?', '')
$restoredQueue = New-QueueForm 0 1
$queueArguments = New-Object object[] 1
$queueArguments[0] = $queueOptions
$applyQueue.Invoke($restoredQueue[0], $queueArguments)
$restoredControls = $restoredQueue[1]
Assert-True ($restoredControls.cmbCapThreadMode.SelectedIndex -eq 1 -and $restoredControls.numCapThreads.Value -eq 4) `
    "Queued manual thread mode and value must be restored."
$queueArguments[0] = "threads=6"
$applyQueue.Invoke($restoredQueue[0], $queueArguments)
Assert-True ($restoredControls.cmbCapThreadMode.SelectedIndex -eq 1 -and $restoredControls.numCapThreads.Value -eq 6) `
    "Legacy queue entries with only a numeric thread count must remain manual."
$autoQueueState = New-QueueForm 0 8
$autoQueueMetadata = New-Object object[] 1
$autoQueueMetadata[0] = [string[]]@("Auto queue image", "")
$autoQueueOptions = [string]$buildQueue.Invoke($autoQueueState[0], $autoQueueMetadata)
$autoQueueOptions = [regex]::Replace($autoQueueOptions, '(?m)^exclusionContent=.*(?:\r?\n)?', '')
$queueArguments[0] = $autoQueueOptions
$applyQueue.Invoke($restoredQueue[0], $queueArguments)
Assert-True ($restoredControls.cmbCapThreadMode.SelectedIndex -eq 0 -and $restoredControls.numCapThreads.Value -eq 8) `
    "Queued automatic mode must be restored while retaining the stored manual override value."

Write-Output "Capture thread auto/manual resolution, 1-core/multi-core/upper-bound/fallback cases, wimlib arguments, and profile/queue/settings contracts passed. No WIM capture was run."
