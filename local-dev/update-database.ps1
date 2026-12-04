# Brings the local database up to date with the committed migrations. Safe to run every time:
# when nothing is new it only reads the migration history (a second or two).
#   powershell -ExecutionPolicy Bypass -File local-dev\update-database.ps1 [-Database SoloMate_Local]
# start-backend.ps1 runs this automatically, so after "git pull" just start the backend as usual.
param(
    [string]$Database = 'SoloMate_Local',
    [string]$Server = '(localdb)\MSSQLLocalDB'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent

# Migrations in this checkout (file names like 20261204031852_PlacePhotosAndListingMapPoint.cs).
$expected = @(Get-ChildItem (Join-Path $repo 'Migrations') -Filter '*.cs' |
    Where-Object { $_.Name -notlike '*.Designer.cs' -and $_.BaseName -match '^\d{14}_' } |
    ForEach-Object BaseName | Sort-Object)

# Migrations the database already has.
$applied = @()
try {
    $applied = @(sqlcmd -S $Server -E -d $Database -h -1 -W -l 30 -Q "SET NOCOUNT ON; IF OBJECT_ID(N'dbo.__EFMigrationsHistory') IS NOT NULL SELECT MigrationId FROM dbo.__EFMigrationsHistory" 2>$null |
        ForEach-Object { "$_".Trim() } | Where-Object { $_ -match '^\d{14}_' })
} catch { $applied = @() }

$missing = @($expected | Where-Object { $_ -notin $applied })
if ($missing.Count -eq 0) {
    Write-Host "Database $Database is up to date ($($expected.Count) migrations)."
    return
}

Write-Host "Database $Database is missing $($missing.Count) migration(s) - applying them now:" -ForegroundColor Yellow
$missing | ForEach-Object { Write-Host "  $_" }

# dotnet-ef 8 (setup.ps1 installs it; install it here too for a fresh PC).
$env:PATH = "$env:PATH;$env:USERPROFILE\.dotnet\tools"
$efList = dotnet tool list --global
if (-not ($efList -match 'dotnet-ef\s+8\.')) {
    if ($efList -match 'dotnet-ef') { dotnet tool update --global dotnet-ef --version '8.*' | Out-Host }
    else { dotnet tool install --global dotnet-ef --version '8.*' | Out-Host }
}

Push-Location $repo
try {
    dotnet ef database update --project Solo_Mate-backend.csproj --connection "Server=$Server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True"
    if ($LASTEXITCODE -ne 0) { throw 'dotnet ef database update failed (see the error above).' }
} finally {
    Pop-Location
}
Write-Host "Database $Database updated." -ForegroundColor Green
