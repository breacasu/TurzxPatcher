# build.ps1 - Builds TurzxPatcher, runs the admin launch smoke test, stages
# TurzxPatcher.exe into installer\build\, then compiles the Inno Setup installer.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File installer\build.ps1
#
# Optional parameter:
#   -SkipInnoSetup   Build + stage only, don't compile the installer

param(
    [switch]$SkipInnoSetup
)

$ErrorActionPreference = 'Stop'
$repoRoot   = Split-Path $PSScriptRoot
$stagingDir = Join-Path $PSScriptRoot "build"

Write-Host "=== TurzxPatcher Installer Build ==="
Write-Host "  Patcher repo: $repoRoot"
Write-Host "  Staging dir:  $stagingDir"
Write-Host ""

# ---- Clean staging dir ----
if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

# ---- Build TurzxPatcher ----
Write-Host "=== Building TurzxPatcher ==="
dotnet clean (Join-Path $repoRoot "src\TurzxPatcher.csproj") -c Release 2>$null
dotnet build (Join-Path $repoRoot "src\TurzxPatcher.csproj") -c Release
if ($LASTEXITCODE -ne 0) { Write-Error "TurzxPatcher build failed"; exit 1 }

# ---- Run admin launch smoke test ----
Write-Host "=== Running admin launch smoke test ==="
$adminLaunchTest = Join-Path $repoRoot "tests\AdminLaunchTests.csproj"
dotnet build $adminLaunchTest -c Release
if ($LASTEXITCODE -ne 0) { Write-Error "Admin launch smoke test build failed"; exit 1 }
& (Join-Path $repoRoot "tests\RunSmokeTest.ps1") -TimeoutSeconds 30
if ($LASTEXITCODE -ne 0) { Write-Error "Admin launch smoke test failed"; exit 1 }

# ---- Stage TurzxPatcher.exe ----
$patcherOut = Join-Path $repoRoot "src\bin\Release\net48"
Write-Host "`n=== Staging TurzxPatcher ==="
Copy-Item (Join-Path $patcherOut "TurzxPatcher.exe") $stagingDir -Force
Copy-Item (Join-Path $patcherOut "TurzxPatcher.exe.config") $stagingDir -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $stagingDir "*.pdb") -Force -ErrorAction SilentlyContinue

Write-Host "`n=== Staging complete ==="
Get-ChildItem $stagingDir -Recurse | ForEach-Object { Write-Host "  $($_.FullName.Replace($stagingDir, '.'))" }

# ---- Compile installer ----
if ($SkipInnoSetup) {
    Write-Host "`n-SkipInnoSetup: skipping Inno Setup compilation"
    return
}

$iscc = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) not found. Install it to compile the installer."
    Write-Warning "Staged files are in: $stagingDir"
    return
}

$issFile = Join-Path $PSScriptRoot "TurzxPatcher.iss"
Write-Host "`n=== Compiling installer ==="
Write-Host "  ISCC:  $iscc"
Write-Host "  ISS:   $issFile"
& $iscc $issFile
if ($LASTEXITCODE -ne 0) { Write-Error "Inno Setup compilation failed"; exit 1 }

Write-Host "`n=== Done! ==="
$outputDir = Join-Path $PSScriptRoot "output"
if (Test-Path $outputDir) {
    Get-ChildItem $outputDir -Filter "*.exe" | ForEach-Object { Write-Host "  Installer: $($_.FullName)" }
}
