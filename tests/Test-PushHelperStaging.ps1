$ErrorActionPreference = "Stop"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

function Invoke-Git {
    param([string]$Repository, [string[]]$Arguments)
    & git -C $Repository @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "git $($Arguments -join ' ') failed in the staging fixture."
    }
}

function Invoke-StagingValidator {
    param([string]$Repository, [string]$Validator)
    $output = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $Validator `
        -Mode ValidateStaged -RepositoryRoot $Repository 2>&1)
    return [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Output = ($output | Out-String)
    }
}

$root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$validator = Join-Path $root "push-helper-preflight.ps1"
Assert-True (Test-Path -LiteralPath $validator -PathType Leaf) "The local staging validator is missing."

$fixtureRoot = Join-Path $env:TEMP ("AhBi-WimToolkit-staging-fixture-" + [Guid]::NewGuid().ToString("N"))
$repository = Join-Path $fixtureRoot "repo"
[System.IO.Directory]::CreateDirectory($repository) | Out-Null

Invoke-Git $repository @("init", "--quiet")
Invoke-Git $repository @("config", "user.name", "Staging Fixture")
Invoke-Git $repository @("config", "user.email", "fixture@users.noreply.github.com")

[System.IO.File]::WriteAllText((Join-Path $repository "README.md"), "baseline")
Invoke-Git $repository @("add", "--", "README.md")
Invoke-Git $repository @("commit", "--quiet", "-m", "fixture baseline")

[System.IO.File]::WriteAllText((Join-Path $repository "README.md"), "allowlisted staged change")
Invoke-Git $repository @("add", "--", "README.md")
$allowedResult = Invoke-StagingValidator $repository $validator
Assert-True ($allowedResult.ExitCode -eq 0) "An allowlisted staged file was rejected: $($allowedResult.Output)"
Assert-True ($allowedResult.Output.Contains("allowlist and sensitive-content checks passed")) "The valid staged-file check did not report success."
$allowedIndex = @(& git -C $repository diff --cached --name-only)
Assert-True ($LASTEXITCODE -eq 0 -and $allowedIndex -contains "README.md") "The allowlisted staged file was changed or removed from the index."

[System.IO.File]::WriteAllText((Join-Path $repository ".env"), "EXAMPLE_FIXTURE_VALUE=not-a-credential")
[System.IO.File]::WriteAllText((Join-Path $repository "notes.txt"), "unexpected staged fixture")
Invoke-Git $repository @("add", "--", ".env", "notes.txt")
$rejectedResult = Invoke-StagingValidator $repository $validator
Assert-True ($rejectedResult.ExitCode -ne 0) "Sensitive and non-allowlisted staged files were accepted."
Assert-True ($rejectedResult.Output.Contains(".env") -and $rejectedResult.Output.Contains("notes.txt")) "The rejection did not list each staged path."
Assert-True ($rejectedResult.Output.Contains("No files were unstaged or reset")) "The rejection did not confirm the index was preserved."
$rejectedIndex = @(& git -C $repository diff --cached --name-only)
Assert-True ($LASTEXITCODE -eq 0 -and
    $rejectedIndex -contains "README.md" -and
    $rejectedIndex -contains ".env" -and
    $rejectedIndex -contains "notes.txt") "Rejected staged paths were unexpectedly removed from the index."

Write-Output "Push-helper staging fixtures passed: allowlisted staged files are accepted and unexpected/sensitive paths are rejected without changing the index."
Write-Output "Temporary Git fixture retained at: $fixtureRoot"
