# Runs the SoloMate Flutter app in the browser against the local backend: http://localhost:8080
#   cd solomate-backend
#   powershell -ExecutionPolicy Bypass -File local-dev\start-flutter-web.ps1
# Start local-dev\start-backend.ps1 first. Expects solomate-flutter next to solomate-backend
# (same parent folder); otherwise pass -FlutterRepo <path>.
# This is a release build (no hot reload): stop with Ctrl+C and run again after code changes.
#
# Google Maps (optional): %USERPROFILE%\.solomate\google-maps-client-key.txt (Maps JavaScript API key).
# Without a key the app shows the OpenStreetMap fallback map.
param(
    [string]$FlutterRepo = (Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'solomate-flutter'),
    [string]$Api = 'https://localhost:7120'
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path (Join-Path $FlutterRepo 'pubspec.yaml'))) { throw "solomate-flutter not found at $FlutterRepo. Clone it next to solomate-backend or pass -FlutterRepo." }
Set-Location $FlutterRepo

$dir = Join-Path $env:USERPROFILE '.solomate'
$clientFile = Join-Path $dir 'google-maps-client-key.txt'
$defines = @("--dart-define=SOLOMATE_API_ORIGIN=$Api")
if (Test-Path $clientFile) {
    $defines += "--dart-define=GOOGLE_MAPS_API_KEY=$((Get-Content $clientFile -Raw).Trim())"
    Write-Host 'Google Maps: ON (client key)'
} else {
    Write-Host 'Google Maps: OFF (OpenStreetMap fallback)'
}

flutter pub get
flutter run --release -d web-server --web-hostname localhost --web-port 8080 @defines
