# Keeps the Visual Studio user-secrets in step with LocalDB. LocalDB gets a new internal server
# name (DESKTOP-...\LOCALDB#xxxxxxxx) each time it restarts, and the backend's database guards
# compare it. Called automatically before every Visual Studio build by the repository's Directory.Build.targets
# (in the repository root). Never fails the build: on any problem it only prints a warning.
$ErrorActionPreference = 'Stop'
try {
    $project = Join-Path (Split-Path $PSScriptRoot -Parent) 'Solo_Mate-backend.csproj'
    $match = Select-String -Path $project -Pattern '<UserSecretsId>([^<]+)</UserSecretsId>' | Select-Object -First 1
    if (-not $match) { Write-Host 'refresh-vs-db-identity: no UserSecretsId, skipped.'; return }
    $file = Join-Path $env:APPDATA "Microsoft\UserSecrets\$($match.Matches[0].Groups[1].Value)\secrets.json"
    if (-not (Test-Path $file)) { Write-Host 'refresh-vs-db-identity: run local-dev\start-backend.ps1 -SaveForVisualStudio first.'; return }

    $secrets = Get-Content $file -Raw | ConvertFrom-Json
    $server = '(localdb)\MSSQLLocalDB'
    $db = $secrets.'Administration:ApprovedDatabase:DatabaseName'
    if (-not $db) { $db = 'SoloMate_Local' }

    sqllocaldb start MSSQLLocalDB | Out-Null
    $row = sqlcmd -S $server -E -d $db -h -1 -W -s '|' -l 30 -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), database_guid FROM sys.database_recovery_status WHERE database_id = DB_ID()" 2>$null |
        Where-Object { $_ -match '\|' } | Select-Object -First 1
    if (-not $row) { Write-Host "refresh-vs-db-identity: WARNING could not reach $db on LocalDB."; return }
    $name = $row.Split('|')[0].Trim(); $guid = $row.Split('|')[1].Trim()

    $changed = $false
    foreach ($pair in @(
        @('Administration:ApprovedDatabase:ServerName', $name),
        @('ServiceProviders:ApprovedDatabase:ServerName', $name),
        @('Administration:ApprovedDatabase:DatabaseGuid', $guid),
        @('ServiceProviders:ApprovedDatabase:DatabaseGuid', $guid),
        @('TripPlanning:ApprovedDatabaseGuid', $guid))) {
        $key = $pair[0]; $value = $pair[1]
        if ($secrets.PSObject.Properties.Name -contains $key -and $secrets.$key -ne $value) {
            $secrets.$key = $value; $changed = $true
        }
    }
    if ($changed) {
        [IO.File]::WriteAllText($file, ($secrets | ConvertTo-Json -Depth 2), (New-Object Text.UTF8Encoding $false))
        Write-Host "refresh-vs-db-identity: updated to $name."
    } else {
        Write-Host 'refresh-vs-db-identity: up to date.'
    }
} catch {
    Write-Host "refresh-vs-db-identity: WARNING $($_.Exception.Message)"
}
