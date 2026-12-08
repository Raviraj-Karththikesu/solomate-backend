# Runs the SoloMate Flutter app on an Android phone (USB debugging on) or emulator against the local backend.
#   cd solomate-backend
#   powershell -ExecutionPolicy Bypass -File local-dev\start-flutter-android.ps1
# Start local-dev\start-backend.ps1 first, and run local-dev\setup.ps1 once (it exports the dev certificate).
#
# How the phone reaches the backend: "adb reverse" forwards the phone's localhost:7120 to this PC, so the
# app calls https://localhost:7120 - the only name the development certificate is valid for.
# The debug build trusts that one certificate (SOLOMATE_DEV_CERT_PEM_B64); release builds never do.
#
# Google Maps (optional): %USERPROFILE%\.solomate\google-maps-android-key.txt (Maps SDK for Android key,
# restricted to package com.solomate.solomate_flutter + your debug SHA-1). Without it maps fall back to OpenStreetMap.
param(
    [string]$FlutterRepo = (Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'solomate-flutter'),
    [string]$Api = 'https://localhost:7120',
    [string]$Device = ''
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path (Join-Path $FlutterRepo 'pubspec.yaml'))) { throw "solomate-flutter not found at $FlutterRepo. Clone it next to solomate-backend or pass -FlutterRepo." }
Set-Location $FlutterRepo

$dir = Join-Path $env:USERPROFILE '.solomate'
$keyFile = Join-Path $dir 'google-maps-android-key.txt'
$certFile = Join-Path $dir 'solomate-dev-cert.crt'
$defines = @("--dart-define=SOLOMATE_API_ORIGIN=$Api")

if (Test-Path $keyFile) {
    $key = (Get-Content $keyFile -Raw).Trim()
    if ($key) {
        $env:ORG_GRADLE_PROJECT_GOOGLE_MAPS_API_KEY = $key
        $defines += "--dart-define=GOOGLE_MAPS_API_KEY=$key"
        Write-Host 'Google Maps: ON (Android key file)'
    }
} else {
    Write-Host 'Google Maps: OFF (OpenStreetMap fallback)'
}

if (-not (Test-Path $certFile)) {
    New-Item -ItemType Directory -Force $dir | Out-Null
    dotnet dev-certs https --export-path $certFile --format Pem --no-password | Out-Null
    Remove-Item (Join-Path $dir 'solomate-dev-cert.key') -ErrorAction SilentlyContinue
}
$pem = [Convert]::ToBase64String([IO.File]::ReadAllBytes($certFile))
$defines += "--dart-define=SOLOMATE_DEV_CERT_PEM_B64=$pem"
Write-Host 'Backend certificate: trusted in this debug build'

# adb from PATH, otherwise from the Android SDK (Android Studio does not add it to PATH).
$adb = (Get-Command adb -ErrorAction SilentlyContinue).Source
if (-not $adb) {
    foreach ($sdk in @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, (Join-Path $env:LOCALAPPDATA 'Android\Sdk'))) {
        if ($sdk -and (Test-Path (Join-Path $sdk 'platform-tools\adb.exe'))) { $adb = Join-Path $sdk 'platform-tools\adb.exe'; break }
    }
}
if (-not $adb) { throw 'adb not found. Install "Android SDK Platform-Tools" in Android Studio (SDK Manager).' }

$adbArgs = @()
if ($Device) { $adbArgs = @('-s', $Device) }
if ($Api -match '^https://localhost:(\d+)') {
    $port = $Matches[1]
    & $adb @adbArgs reverse "tcp:$port" "tcp:$port" | Out-Null
    Write-Host "adb reverse: phone localhost:$port -> this PC"
}

$deviceArgs = @()
if ($Device) { $deviceArgs = @('-d', $Device) }
flutter pub get
flutter run @deviceArgs @defines
