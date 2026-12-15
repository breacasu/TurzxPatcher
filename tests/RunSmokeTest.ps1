param(
    [int]$TimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'bin\Release\net48\AdminLaunchTests.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    throw "Smoke test executable not found: $exe"
}

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $exe
$psi.UseShellExecute = $false
$process = New-Object System.Diagnostics.Process
$process.StartInfo = $psi
[void]$process.Start()
if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    try { $process.Kill() } catch { }
    throw "AdminLaunch smoke test timed out after $TimeoutSeconds seconds."
}

if ($process.ExitCode -ne 0) {
    throw "AdminLaunch smoke test failed with exit code $($process.ExitCode)."
}
