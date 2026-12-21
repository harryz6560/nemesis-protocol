param(
    [string]$RunId = "vexarion_v1",
    [switch]$Resume
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$VenvDir = Join-Path $PSScriptRoot ".venv"
$ConfigPath = Join-Path $PSScriptRoot "boss_config.yaml"

Write-Host "=== NEMESIS PROTOCOL: ML-Agents Offline Trainer ===" -ForegroundColor Cyan

# Ensure we have a Python 3.10 venv (mlagents 1.1.0 requires Python 3.10.x)
if (-not (Test-Path $VenvDir)) {
    $PyLauncher = Get-Command py -ErrorAction SilentlyContinue
    if ($PyLauncher) {
        Write-Host "Creating Python 3.10 virtual environment at $VenvDir..." -ForegroundColor Cyan
        & $PyLauncher.Source -3.10 -m venv $VenvDir
    } else {
        Write-Host "ERROR: Could not find 'py -3.10'. Install Python 3.10.11 and re-run." -ForegroundColor Red
        exit 1
    }
}

$VenvPython = Join-Path $VenvDir "Scripts\python.exe"
$MlagentsExe = Join-Path $VenvDir "Scripts\mlagents-learn.exe"

if (-not (Test-Path $MlagentsExe)) {
    Write-Host "Installing mlagents==1.1.0 into venv (first run only)..." -ForegroundColor Cyan
    & $VenvPython -m pip install --upgrade pip
    & $VenvPython -m pip install "setuptools==80.9.0" "mlagents==1.1.0"
}

Write-Host ""
Write-Host "Next steps:" -ForegroundColor Green
Write-Host "  1. In Unity, open: Tools -> Nemesis Protocol -> Build Colosseum (Training - 4x Parallel)"
Write-Host "  2. Wait for 'Listening on port 5004' below, then press PLAY in Unity."
Write-Host "  3. After training finishes, copy results\$RunId\VexarionDragon.onnx into Assets\_Project\Models\"
Write-Host "     and assign it to Vexarion -> Behavior Parameters -> Model (Behavior Type = Inference Only)."
Write-Host ""

$LearnArgs = @($ConfigPath, "--run-id=$RunId")
if ($Resume) { $LearnArgs += "--resume" }

Push-Location $ProjectRoot
try {
    & $MlagentsExe @LearnArgs
} finally {
    Pop-Location
}
