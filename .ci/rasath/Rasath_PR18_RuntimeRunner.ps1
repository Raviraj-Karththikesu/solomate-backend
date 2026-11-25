param(
    [Parameter(Mandatory = $true)]
    [string]$PackageZip,

    [switch]$ConfirmTrustedComputer
)

$ErrorActionPreference = "Stop"

if (-not $ConfirmTrustedComputer) {
    throw "Run only on an approved trusted development computer."
}

$expectedHash = "54DC23EDC0AD189584ED11586C4EE0D8C2386CA8B832904766A0934B21A95802"

$db = "SoloMateDb_Rasath_PR18_Release08_f2713fb"
$server = "(localdb)\MSSQLLocalDB"
$connection = "Server=$server;Database=$db;Integrated Security=True;TrustServerCertificate=True"

$dotnet = (Get-Command dotnet.exe -ErrorAction Stop).Source

$sqlCommand = Get-Command sqlcmd.exe -ErrorAction SilentlyContinue

if ($sqlCommand) {
    $sqlcmd = $sqlCommand.Source
}
else {
    $sqlcmd = "C:\Program Files\Microsoft SQL Server\Client SDK\ODBC\170\Tools\Binn\SQLCMD.EXE"
}

if (-not (Test-Path $sqlcmd)) {
    throw "SQLCMD is required."
}

$PackageZip = (Resolve-Path -LiteralPath $PackageZip).Path

if ((Get-FileHash $PackageZip -Algorithm SHA256).Hash -ne
    $expectedHash) {

    throw "Package SHA256 mismatch."
}

$stamp = Get-Date -Format "yyyyMMdd-HHmmss-fff"

$work = Join-Path `
    (Split-Path $PackageZip -Parent) `
    "Rasath_PR18_Execution_$stamp"

$evidence = "$work\RuntimeEvidence"

Expand-Archive `
    -LiteralPath $PackageZip `
    -DestinationPath $work

$manifest = @(
    Import-Csv "$work\SHA256Manifest.csv"
)

if ($manifest.Count -ne 823) {
    throw "Package manifest count mismatch."
}

foreach ($item in $manifest) {

    if ($item.RelativePath -match
        '(^[/\\])|(^|[/\\])\.\.([/\\]|$)|:') {

        throw "Unsafe manifest path."
    }

    $file = Join-Path $work $item.RelativePath

    if (-not (Test-Path $file -PathType Leaf)) {
        throw "Packaged file missing."
    }

    if ((Get-Item $file).Length -ne [long]$item.Size -or
        (Get-FileHash $file -Algorithm SHA256).Hash -ne
        $item.SHA256) {

        throw "Packaged file integrity failed."
    }
}

$actualFiles = @(
    Get-ChildItem $work -Recurse -File -Force
)

if ($actualFiles.Count -ne 824) {
    throw "Unexpected extracted package inventory."
}

New-Item -ItemType Directory `
    -Path $evidence |
    Out-Null

Write-Host "PASS: 823/823 packaged files verified"

$expectedMigrations = @(
    "20261120103807_InitialSharedFoundation"
    "20261121043600_ProfileSettingsFoundation"
    "20261122044611_ConnectMeCoreFoundation"
    "20261122052525_ReportingAdminFoundation"
    "20261122060726_ServiceProviderFoundation"
    "20261122072649_NotificationsFoundation"
    "20261122143826_HelpMeFoundation"
    "20261122162030_AccountRestrictionFoundation"
)

function Invoke-SqlCheck {

    param(
        [string]$Database,
        [string]$Query,
        [string]$LogName
    )

    & $sqlcmd `
        -S $server `
        -E -d $Database `
        -I -b -r1 `
        -Q $Query `
        -o "$evidence\$LogName.txt"

    if ($LASTEXITCODE -ne 0) {
        throw "SQL verification failed: $LogName"
    }

    Get-Content "$evidence\$LogName.txt"
}

function Assert-DatabaseBaseline {

    param([string]$Label)

    $migrationList = (
        $expectedMigrations |
        ForEach-Object { "N'$_'" }
    ) -join ","

    $query = @"
SET NOCOUNT ON;

IF DB_NAME() <> N'$db'
    THROW 51000, 'Incorrect database target.', 1;

IF (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory) <> 8
    THROW 51001, 'Migration count mismatch.', 1;

IF EXISTS (
    SELECT 1
    FROM dbo.__EFMigrationsHistory
    WHERE MigrationId NOT IN ($migrationList)
       OR ProductVersion <> N'8.0.22'
)
    THROW 51002, 'Unexpected migration history.', 1;

IF (
    SELECT COUNT(*)
    FROM sys.tables
    WHERE is_ms_shipped = 0
) <> 56
    THROW 51003, 'Unexpected table inventory.', 1;

IF EXISTS (
    SELECT 1
    FROM sys.foreign_keys
    WHERE is_disabled = 1 OR is_not_trusted = 1
)
    THROW 51004, 'Foreign key integrity failed.', 1;

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE is_disabled = 1 OR is_not_trusted = 1
)
    THROW 51005, 'Check constraint integrity failed.', 1;

DECLARE @table nvarchar(517);
DECLARE @query nvarchar(max);
DECLARE @hasRows bit;

DECLARE table_cursor CURSOR LOCAL FAST_FORWARD FOR
SELECT QUOTENAME(SCHEMA_NAME(schema_id))
       + N'.' + QUOTENAME(name)
FROM sys.tables
WHERE is_ms_shipped = 0
AND name <> N'__EFMigrationsHistory';

OPEN table_cursor;

FETCH NEXT FROM table_cursor INTO @table;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @query =
        N'SELECT @found = CASE WHEN EXISTS '
        + N'(SELECT 1 FROM ' + @table
        + N') THEN 1 ELSE 0 END;';

    EXEC sys.sp_executesql
        @query,
        N'@found bit OUTPUT',
        @found = @hasRows OUTPUT;

    IF @hasRows = 1
    BEGIN
        PRINT @table;
        THROW 51006, 'Unexpected persistent fixture rows.', 1;
    END;

    FETCH NEXT FROM table_cursor INTO @table;
END;

CLOSE table_cursor;
DEALLOCATE table_cursor;

DBCC CHECKDB WITH NO_INFOMSGS, ALL_ERRORMSGS;

PRINT 'PASS: Exact database baseline and integrity';
"@

    Invoke-SqlCheck `
        -Database $db `
        -Query $query `
        -LogName "Database-$Label"
}

$projects = @(
    @{
        Name = "HomeDashboardTests"
        File = "HomeDashboardTests\HomeDashboardTests.csproj"
        Args = @()
    },
    @{
        Name = "ValidationTests"
        File = "ValidationTests\ValidationTests.csproj"
        Args = @()
    },
    @{
        Name = "AccountRestrictionTests"
        File = "AccountRestrictionTests\AccountRestrictionTests.csproj"
        Args = @("--approved-isolated-test", $db)
    },
    @{
        Name = "PreferenceConcurrencyTests"
        File = "PreferenceConcurrencyTests\PreferenceConcurrencyTests.csproj"
        Args = @("--approved-isolated-test", $db)
    },
    @{
        Name = "SmokeTests"
        File = "SmokeTests\ProfileSmoke.csproj"
        Args = @("--approved-isolated-test")
    },
    @{
        Name = "RestJwtTests"
        File = "RestJwtTests\RestJwtTests.csproj"
        Args = @("--approved-isolated-test", $db)
    }
)

Write-Host "`n===== STRICT REGRESSION BUILD ====="

foreach ($item in $projects) {

    & $dotnet build `
        "$work\$($item.File)" `
        -c Release -m:1 -warnaserror

    if ($LASTEXITCODE -ne 0) {
        throw "Build failed: $($item.Name)"
    }
}

Write-Host "PASS: Six regression projects compiled"

Write-Host "`n===== OFFICIAL SQL RELEASE VERIFICATION ====="

$release07Hash = "0268FF09415070AEBFF6A9FF48E7C62CDC61D116D694B776D1FBD433280055FD"

$release08Hash = "BB8AE6B84DC2C036DE2EDB0032775BD56E567E6A8998A544944DA505CEF46D4B"

if ((Get-FileHash "$work\SQL\Release07.zip").Hash -ne
    $release07Hash -or
    (Get-FileHash "$work\SQL\Release08.zip").Hash -ne
    $release08Hash) {

    throw "Official SQL release integrity failed."
}

Expand-Archive `
    "$work\SQL\Release07.zip" `
    "$work\SQL\Release07"

Expand-Archive `
    "$work\SQL\Release08.zip" `
    "$work\SQL\Release08"

$sqlFiles = @(
    Get-ChildItem `
        "$work\SQL\Release07",
        "$work\SQL\Release08" `
        -Recurse -File -Filter "*.sql"
)

if ($sqlFiles.Count -ne 8) {
    throw "Unexpected SQL migration script count."
}

$orderedScripts = @()

foreach ($migration in $expectedMigrations) {

    $matchesFound = @(
        $sqlFiles |
        Where-Object {
            ($_.Name -like "*$migration.sql") -or (
    ($migration -eq "20261122162030_AccountRestrictionFoundation") -and
    ($_.FullName -like "*\SQL\Release08\*") -and
    ((Get-Content -LiteralPath $_.FullName -Raw) -match ([regex]::Escape($migration)))
)
        }
    )

    if ($matchesFound.Count -ne 1) {
        throw "Migration script missing or duplicated: $migration"
    }

    $orderedScripts += $matchesFound[0]
}

Write-Host "PASS: Eight official migration scripts identified"

Write-Host "`n===== CREATE FRESH ISOLATED DATABASE ====="

Invoke-SqlCheck `
    -Database "master" `
    -Query "
        IF DB_ID(N'$db') IS NOT NULL
            THROW 51010, 'Existing database must not be overwritten.', 1;

        EXEC(N'CREATE DATABASE [$db]');
    " `
    -LogName "DatabaseCreation"

foreach ($file in $orderedScripts) {

    $wrapper = "$evidence\Apply-$($file.Name)"

    $wrapperContent = @"
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO
:r "$($file.FullName)"
"@

    Set-Content `
        -LiteralPath $wrapper `
        -Value $wrapperContent `
        -Encoding UTF8

    & $sqlcmd `
        -S $server `
        -E -d $db `
        -I -b -r1 `
        -i $wrapper `
        -o "$evidence\$($file.BaseName).log"

    if ($LASTEXITCODE -ne 0) {
        throw "Official SQL migration failed."
    }

    Write-Host "PASS: $($file.Name)"
}

Assert-DatabaseBaseline "Initial"

Write-Host "`n===== PREPARE ISOLATED RUNTIME ENVIRONMENT ====="

$keyBytes = New-Object byte[] 64
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()

try {
    $rng.GetBytes($keyBytes)
}
finally {
    $rng.Dispose()
}

$environment = @{
    "ASPNETCORE_ENVIRONMENT" = "Development"
    "DOTNET_ENVIRONMENT" = "Development"
    "ASPNETCORE_URLS" = "http://127.0.0.1:5188"
    "Jwt__Enabled" = "true"
    "Jwt__Issuer" = "SoloMate-PR18-Isolated"
    "Jwt__Audience" = "SoloMate-PR18-Tests"
    "Jwt__SigningKey" = [Convert]::ToBase64String($keyBytes)
    "ConnectionStrings__SoloMate" = $connection
    "RASATH_RELEASE08_SQL_TEST_CONNECTION" = $connection
    "HomeProfileSettingsDemo__Enabled" = "true"
    "ConnectMe__Enabled" = "false"
    "ConnectMe__SignalR__Enabled" = "false"
    "Administration__Enabled" = "false"
    "ServiceProviders__Enabled" = "false"
}

[Array]::Clear($keyBytes, 0, $keyBytes.Length)

$previous = @{}
$backendProcess = $null
$results = @()

try {

    foreach ($name in $environment.Keys) {

        $previous[$name] = [Environment]::GetEnvironmentVariable(
            $name, "Process"
        )

        [Environment]::SetEnvironmentVariable(
            $name,
            $environment[$name],
            "Process"
        )
    }

    foreach ($item in $projects) {

        Write-Host "`n===== EXECUTE $($item.Name) ====="

        Assert-DatabaseBaseline "$($item.Name)-Before"

        if ($item.Name -eq "RestJwtTests") {

            $listener = New-Object `
                System.Net.Sockets.TcpListener `
                -ArgumentList @(
                    [System.Net.IPAddress]::Loopback,
                    5188
                )

            try {
                $listener.Start()
            }
            finally {
                $listener.Stop()
            }

            $backendExe = "$work\Source\bin\Release\net8.0\Solo_Mate-backend.exe"

            if (-not (Test-Path $backendExe)) {
                throw "Compiled backend executable missing."
            }

            $backendProcess = Start-Process `
                -FilePath $backendExe `
                -WorkingDirectory "$work\Source" `
                -RedirectStandardOutput "$evidence\Backend.stdout.txt" `
                -RedirectStandardError "$evidence\Backend.stderr.txt" `
                -PassThru

            $ready = $false

            for ($attempt = 0; $attempt -lt 30; $attempt++) {

                if ($backendProcess.HasExited) {
                    throw "Backend exited during startup."
                }

                try {

                    $swagger = Invoke-WebRequest `
                        -Uri "http://127.0.0.1:5188/swagger/v1/swagger.json" `
                        -UseBasicParsing `
                        -TimeoutSec 2

                    if ($swagger.StatusCode -eq 200) {
                        $ready = $true
                        break
                    }
                }
                catch {
                    Start-Sleep -Seconds 1
                }
            }

            if (-not $ready) {
                throw "Isolated backend startup failed."
            }

            $swagger.Content | Set-Content `
                "$evidence\Swagger.json" `
                -Encoding UTF8

            Write-Host "PASS: Isolated HTTP host available"
        }

        $projectPath = "$work\$($item.File)"

        $arguments = @(
            "run",
            "--project",
            $projectPath,
            "--configuration",
            "Release",
            "--no-build",
            "--no-launch-profile"
        )

        if ($item.Args.Count -gt 0) {
            $arguments += "--"
            $arguments += $item.Args
        }

        $exitCode = -1

        try {

            & $dotnet @arguments |
                Tee-Object "$evidence\$($item.Name).log"

            $exitCode = $LASTEXITCODE
        }
        finally {

            $results += [PSCustomObject]@{
                TestProject = $item.Name
                ExitCode = $exitCode
                Result = if ($exitCode -eq 0) {
                    "PASS"
                } else {
                    "FAIL OR BLOCKED"
                }
            }

            $results | Export-Csv `
                "$evidence\RegressionResults.csv" `
                -NoTypeInformation

            Assert-DatabaseBaseline "$($item.Name)-After"
        }

        if ($exitCode -ne 0) {
            throw "Regression failed or blocked: $($item.Name)"
        }
    }
}
finally {

    if ($backendProcess -and
        -not $backendProcess.HasExited) {

        Stop-Process `
            -Id $backendProcess.Id

        $backendProcess.WaitForExit()
    }

    foreach ($name in $previous.Keys) {

        [Environment]::SetEnvironmentVariable(
            $name,
            $previous[$name],
            "Process"
        )
    }

    $environment.Remove("Jwt__SigningKey")
}

Assert-DatabaseBaseline "Final"

$results | Format-Table -AutoSize

$passed = @(
    $results | Where-Object {
        $_.ExitCode -eq 0
    }
).Count

if ($passed -ne 6) {
    throw "Full regression execution incomplete."
}

Write-Host "`n===== TRUSTED RUNTIME FINAL SUMMARY ====="

[PSCustomObject]@{
    OverallStatus             = "SIX SUITES PASSED"
    ActualRegressionProjects  = "$passed/6 PASS"
    OfficialSqlMigrations     = "8/8"
    DatabaseIntegrity         = "PASS"
    SyntheticFixtureCleanup   = "PASS"
    HttpJwtRegression         = "PASS"
    RepositoryConcurrency     = "PASS"
    PreferenceStaleRejection  = "NOT IMPLEMENTED"
    OtherModuleActivation     = "NONE"
    ExistingDatabaseModified  = "NO"
    SecurityPolicyModified    = "NO"
    GitCommit                 = "NOT PERFORMED"
    GitPush                   = "NOT PERFORMED"
    FinalMergeApproval        = "PENDING"
    EvidenceFolder            = $evidence
} | Format-List

