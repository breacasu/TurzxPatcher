param(
    [int]$TimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'bin\Release\net48\AdminLaunchTests.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    throw "Smoke test executable not found: $exe"
}

$process = Start-Process -FilePath $exe -PassThru -NoNewWindow
if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    throw "AdminLaunch smoke test timed out after $TimeoutSeconds seconds."
}

if ($process.ExitCode -ne 0) {
    throw "AdminLaunch smoke test failed with exit code $($process.ExitCode)."
}
