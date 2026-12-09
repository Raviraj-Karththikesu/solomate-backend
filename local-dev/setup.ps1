# One-time setup for running SoloMate on this PC (Windows). Safe to run again.
#   cd solomate-backend
#   powershell -ExecutionPolicy Bypass -File local-dev\setup.ps1
#
# What it does:
#   1. Checks the tools (dotnet 8, SQL LocalDB, sqlcmd, Flutter, Mailpit).
#   2. Trusts the ASP.NET HTTPS development certificate (Windows asks once: click Yes).
#   3. Installs the dotnet-ef 8 tool if missing.
#   4. Creates your OWN local database (default SoloMate_Local) from the committed migrations.
#   5. Loads the demo catalogue and ready demo accounts (local-dev\seed-demo.sql).
#   6. Exports the dev certificate's public part for the Android debug build.
#   7. Optionally unlocks the team keys (Gmail emails, Google Maps) from local-dev\secrets.enc with
#      the team password from the project lead. Press Enter to skip: everything still runs.
param(
    [string]$Database = 'SoloMate_Local'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$server = '(localdb)\MSSQLLocalDB'

function Step($text) { Write-Host ''; Write-Host "== $text" -ForegroundColor Cyan }
function Need($cmd, $hint) {
    if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) {
        Write-Host "MISSING: $cmd  ->  $hint" -ForegroundColor Red
        return $false
    }
    return $true
}

Step 'Checking tools'
$ok = $true
$ok = (Need 'dotnet' 'install the .NET 8 SDK: winget install Microsoft.DotNet.SDK.8') -and $ok
$ok = (Need 'sqllocaldb' 'install SQL Server Express LocalDB: winget install Microsoft.SQLServer.2022.Express (choose LocalDB), or the LocalDB option of the SQL Server Express installer') -and $ok
$ok = (Need 'sqlcmd' 'install sqlcmd: winget install Microsoft.Sqlcmd') -and $ok
if (-not $ok) { throw 'Install the missing tools above, open a NEW PowerShell window, and run setup again.' }
# The backend targets .NET 8: any SDK 8 or newer builds it, and it runs on the ASP.NET Core 8 runtime
# (included with the .NET 8 SDK).
$sdkOk = @(dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 8 }).Count -gt 0
$runtimeOk = @(dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft\.AspNetCore\.App 8\.' }).Count -gt 0
if (-not ($sdkOk -and $runtimeOk)) { throw '.NET 8 not found (needs a .NET SDK 8+ and the ASP.NET Core 8 runtime). Install it: winget install Microsoft.DotNet.SDK.8' }
if (-not (Get-Command flutter -ErrorAction SilentlyContinue)) { Write-Host 'Flutter not found - only needed for the app (https://docs.flutter.dev/get-started/install/windows).' -ForegroundColor Yellow }
if (-not (Get-Command mailpit -ErrorAction SilentlyContinue)) {
    Write-Host 'Mailpit not found (catches verification emails locally). Installing with winget...' -ForegroundColor Yellow
    try { winget install --id axllent.mailpit -e --accept-source-agreements --accept-package-agreements | Out-Host }
    catch { Write-Host 'winget failed. Install it yourself: winget install axllent.mailpit' -ForegroundColor Yellow }
}

Step 'Trusting the HTTPS development certificate (click Yes if Windows asks)'
dotnet dev-certs https --trust | Out-Host

Step 'dotnet-ef tool'
$efList = dotnet tool list --global
if (-not ($efList -match 'dotnet-ef\s+8\.')) {
    if ($efList -match 'dotnet-ef') { dotnet tool update --global dotnet-ef --version '8.*' | Out-Host }
    else { dotnet tool install --global dotnet-ef --version '8.*' | Out-Host }
}
$env:PATH = "$env:PATH;$env:USERPROFILE\.dotnet\tools"

Step 'Starting LocalDB'
sqllocaldb start MSSQLLocalDB | Out-Host

Step "Creating / updating database $Database from the committed migrations"
Set-Location $repo
dotnet ef database update --project Solo_Mate-backend.csproj --connection "Server=$server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True"
if ($LASTEXITCODE -ne 0) { throw 'dotnet ef database update failed (see the error above).' }

Step 'Loading demo catalogue and demo accounts'
sqlcmd -S $server -E -I -x -b -l 30 -d $Database -i (Join-Path $PSScriptRoot 'seed-demo.sql')
if ($LASTEXITCODE -ne 0) { throw 'Seeding failed (see the error above).' }

Step 'Local folder %USERPROFILE%\.solomate (optional keys live here, never in git)'
$dir = Join-Path $env:USERPROFILE '.solomate'
New-Item -ItemType Directory -Force $dir | Out-Null
$cert = Join-Path $dir 'solomate-dev-cert.crt'
if (-not (Test-Path $cert)) {
    dotnet dev-certs https --export-path $cert --format Pem --no-password | Out-Null
    Remove-Item (Join-Path $dir 'solomate-dev-cert.key') -ErrorAction SilentlyContinue
}
Write-Host "Dev certificate (public part) for Android: $cert"

Step 'Team keys: Gmail verification emails and Google Maps (local-dev\secrets.enc)'
$haveKeys = (Test-Path (Join-Path $dir 'gmail-smtp.xml')) -or (Test-Path (Join-Path $dir 'google-maps-key.txt'))
if ($haveKeys) {
    Write-Host 'Keys already present in %USERPROFILE%\.solomate - skipped (run local-dev\unlock-secrets.ps1 -Force to refresh).'
} elseif (Test-Path (Join-Path $PSScriptRoot 'secrets.enc')) {
    Write-Host 'Enter the team password from the project lead, or just press Enter to skip'
    Write-Host '(without it: emails go to the local Mailpit inbox, maps use OpenStreetMap).'
    $secure = Read-Host 'Team password' -AsSecureString
    if ($secure.Length -gt 0) {
        $env:SOLOMATE_TEAM_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
        try { & (Join-Path $PSScriptRoot 'unlock-secrets.ps1') }
        catch { Write-Host "Keys not unlocked: $($_.Exception.Message) Run local-dev\unlock-secrets.ps1 later." -ForegroundColor Yellow }
        finally { Remove-Item env:SOLOMATE_TEAM_PASSWORD -ErrorAction SilentlyContinue }
    } else {
        Write-Host 'Skipped. Run local-dev\unlock-secrets.ps1 any time later.'
    }
}

Write-Host ''
Write-Host 'Setup finished.' -ForegroundColor Green
Write-Host 'Next: double-click local-dev\START-SOLOMATE.cmd (starts backend, admin web and app), or each in its own window:'
Write-Host '  powershell -ExecutionPolicy Bypass -File local-dev\start-backend.ps1'
Write-Host '  powershell -ExecutionPolicy Bypass -File local-dev\start-flutter-web.ps1     ->  http://localhost:8080'
Write-Host 'Sign in with admin@solomate.test / provider@solomate.test / traveler@solomate.test, password Demo@12345'
