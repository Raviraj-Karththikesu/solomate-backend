# Starts the whole SoloMate stack with ONE command (or double-click START-SOLOMATE.cmd):
#   cd solomate-backend
#   powershell -ExecutionPolicy Bypass -File local-dev\start-all.ps1
#
# 1. First time only: runs setup.ps1 (database, demo data, HTTPS certificate).
# 2. Opens one window each for: backend API, Angular admin/provider web, Flutter app (web).
# 3. Opens the browser pages when each one is ready.
# Close a window (or press Ctrl+C in it) to stop that part.
#
# Options: -SkipAdmin (no Angular), -SkipApp (no Flutter), -Setup (run setup.ps1 again, e.g. to
# reload the demo data; new migrations are applied automatically), -Database <name> (default SoloMate_Local).
param(
    [string]$Database = 'SoloMate_Local',
    [switch]$SkipAdmin,
    [switch]$SkipApp,
    [switch]$Setup
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$angular = Join-Path $root 'solomate-angular'
$flutter = Join-Path $root 'solomate-flutter'

function Step($text) { Write-Host ''; Write-Host "== $text" -ForegroundColor Cyan }

function Open-Window($title, $script) {
    # Each part runs in its own PowerShell window that stays open, so errors stay visible.
    $full = "`$Host.UI.RawUI.WindowTitle = '$title'; $script"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($full))
    Start-Process powershell -ArgumentList '-NoExit', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded | Out-Null
}

function Test-Port($port) {
    $client = New-Object Net.Sockets.TcpClient
    try { $client.Connect('localhost', $port); return $true } catch { return $false } finally { $client.Dispose() }
}

function Wait-Url($url, $minutes, $name) {
    $deadline = (Get-Date).AddMinutes($minutes)
    Write-Host "Waiting for $name ($url)..." -NoNewline
    while ((Get-Date) -lt $deadline) {
        try {
            $null = Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 5
            Write-Host ' ready' -ForegroundColor Green
            return $true
        } catch {
            Write-Host '.' -NoNewline
            Start-Sleep -Seconds 5
        }
    }
    Write-Host ' not ready yet - check its window for errors.' -ForegroundColor Yellow
    return $false
}

# ---------------------------------------------------------------------------
Step 'Checking repositories'
Write-Host "solomate-backend : $(Split-Path $here -Parent)"
if (-not $SkipAdmin -and -not (Test-Path (Join-Path $angular 'package.json'))) {
    Write-Host "solomate-angular not found next to solomate-backend - skipping the admin web." -ForegroundColor Yellow
    $SkipAdmin = $true
}
if (-not $SkipApp -and -not (Test-Path (Join-Path $flutter 'pubspec.yaml'))) {
    Write-Host "solomate-flutter not found next to solomate-backend - skipping the Flutter app." -ForegroundColor Yellow
    $SkipApp = $true
}
if (-not $SkipAdmin -and -not (Get-Command npm -ErrorAction SilentlyContinue)) {
    Write-Host 'Node.js (npm) is not installed - skipping the admin web. Install: winget install OpenJS.NodeJS.LTS' -ForegroundColor Yellow
    $SkipAdmin = $true
}
if (-not $SkipApp -and -not (Get-Command flutter -ErrorAction SilentlyContinue)) {
    Write-Host 'Flutter is not installed - skipping the Flutter app. See README section 1.' -ForegroundColor Yellow
    $SkipApp = $true
}

# ---------------------------------------------------------------------------
Step 'Checking the local database'
sqllocaldb start MSSQLLocalDB 2>$null | Out-Null
$exists = $false
try {
    $id = sqlcmd -S '(localdb)\MSSQLLocalDB' -E -h -1 -W -l 30 -Q "SET NOCOUNT ON; SELECT DB_ID('$Database')" 2>$null
    $exists = ($id | Where-Object { $_ -match '^\d+$' }).Count -gt 0
} catch { $exists = $false }

if ($Setup -or -not $exists) {
    Write-Host ($(if ($exists) { 'Running setup again (-Setup).' } else { "Database $Database not found - running first-time setup." }))
    & (Join-Path $here 'setup.ps1') -Database $Database
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw 'setup.ps1 failed - fix the error above and run start-all again.' }
} else {
    Write-Host "Database $Database found (the backend window applies any new migrations before it starts)."
}

# ---------------------------------------------------------------------------
Step 'Starting the backend API (window: SoloMate backend)'
if ((Get-Process Solo_Mate-backend -ErrorAction SilentlyContinue) -or (Test-Port 7120)) {
    Write-Host 'A backend is already running - using it.' -ForegroundColor Yellow
} else {
    $backendScript = Join-Path $here 'start-backend.ps1'
    Open-Window 'SoloMate backend' "& '$backendScript' -Database '$Database'"
}
$backendUp = Wait-Url 'https://localhost:7120/api/health' 4 'backend'

if (-not $SkipAdmin) {
    Step 'Starting the admin / provider web (window: SoloMate admin web)'
    if (Test-Port 4200) {
        Write-Host 'Something is already running on port 4200 - using it.' -ForegroundColor Yellow
    } else {
        Open-Window 'SoloMate admin web' "Set-Location '$angular'; if (-not (Test-Path node_modules)) { npm install }; npm start"
    }
}

if (-not $SkipApp) {
    Step 'Starting the Flutter app (window: SoloMate app) - the first build takes a few minutes'
    if (Test-Port 8080) {
        Write-Host 'Something is already running on port 8080 - using it.' -ForegroundColor Yellow
    } else {
        $appScript = Join-Path $here 'start-flutter-web.ps1'
        Open-Window 'SoloMate app' "& '$appScript'"
    }
}

if ($backendUp) { Start-Process 'http://localhost:8025' }   # Mailpit inbox (email codes)
if (-not $SkipAdmin -and (Wait-Url 'http://localhost:4200' 6 'admin web')) {
    Start-Process 'http://localhost:4200'
}
if (-not $SkipApp -and (Wait-Url 'http://localhost:8080' 12 'Flutter app')) {
    Start-Process 'http://localhost:8080'
}

Step 'SoloMate is running'
Write-Host @"
  Traveler app (Flutter) : http://localhost:8080        traveler@solomate.test
  Admin web              : http://localhost:4200/admin/login              admin@solomate.test
  Provider web           : http://localhost:4200/service-provider/login   provider@solomate.test
                           (or "Create a service provider account" on that page)
  Email codes (Mailpit)  : http://localhost:8025
  API / Swagger          : https://localhost:7120/swagger
  Password for every demo account: Demo@12345

Stop: close the SoloMate windows (or Ctrl+C in each).
"@
