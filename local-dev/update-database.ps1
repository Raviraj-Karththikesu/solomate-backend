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

# Each EF context with its migrations folder and history table (Pack Checker keeps its own).
$contexts = @(
    @{ Name = 'AppDbContext'; Project = 'Solo_Mate-backend.csproj'; Folder = 'Migrations'; History = '__EFMigrationsHistory' },
    @{ Name = 'PackCheckerDbContext'; Project = 'Persistence\PackChecker\SoloMate.PackChecker.Persistence.csproj'
       Folder = 'Persistence\PackChecker\Migrations'; History = '__PackCheckerMigrationsHistory' }
)

$pending = @()
$total = 0
foreach ($context in $contexts) {
    # Migrations in this checkout (file names like 20261204031852_PlacePhotosAndListingMapPoint.cs).
    $folder = Join-Path $repo $context.Folder
    if (-not (Test-Path $folder)) { continue }
    $expected = @(Get-ChildItem $folder -Filter '*.cs' |
        Where-Object { $_.Name -notlike '*.Designer.cs' -and $_.BaseName -match '^\d{14}_' } |
        ForEach-Object BaseName | Sort-Object)
    $total += $expected.Count

    # Migrations the database already has.
    $applied = @()
    try {
        $applied = @(sqlcmd -S $Server -E -d $Database -h -1 -W -l 30 -Q "SET NOCOUNT ON; IF OBJECT_ID(N'dbo.$($context.History)') IS NOT NULL SELECT MigrationId FROM dbo.$($context.History)" 2>$null |
            ForEach-Object { "$_".Trim() } | Where-Object { $_ -match '^\d{14}_' })
    } catch { $applied = @() }

    $missing = @($expected | Where-Object { $_ -notin $applied })
    if ($missing.Count -gt 0) { $pending += @{ Context = $context.Name; Project = $context.Project; Missing = $missing } }
}

if ($pending.Count -eq 0) {
    Write-Host "Database $Database is up to date ($total migrations)."
    return
}

foreach ($item in $pending) {
    Write-Host "Database $Database is missing $($item.Missing.Count) $($item.Context) migration(s) - applying them now:" -ForegroundColor Yellow
    $item.Missing | ForEach-Object { Write-Host "  $_" }
}

# dotnet-ef 8 (setup.ps1 installs it; install it here too for a fresh PC).
$env:PATH = "$env:PATH;$env:USERPROFILE\.dotnet\tools"
$efList = dotnet tool list --global
if (-not ($efList -match 'dotnet-ef\s+8\.')) {
    if ($efList -match 'dotnet-ef') { dotnet tool update --global dotnet-ef --version '8.*' | Out-Host }
    else { dotnet tool install --global dotnet-ef --version '8.*' | Out-Host }
}

$connection = "Server=$Server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True"
Push-Location $repo
$savedConnection = $env:ConnectionStrings__SoloMate
try {
    # The Pack Checker design-time factory reads the connection from this variable.
    $env:ConnectionStrings__SoloMate = $connection
    foreach ($item in $pending) {
        dotnet ef database update --project $item.Project --startup-project Solo_Mate-backend.csproj --context $item.Context --connection $connection
        if ($LASTEXITCODE -ne 0) { throw "dotnet ef database update ($($item.Context)) failed (see the error above)." }
    }
} finally {
    $env:ConnectionStrings__SoloMate = $savedConnection
    Pop-Location
}
Write-Host "Database $Database updated." -ForegroundColor Green
