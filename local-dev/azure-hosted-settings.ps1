# Builds the backend settings for the free Azure demo deployment
# (App Service + Azure SQL Database, see HostedDatabase.cs).
#
# Returns an ordered hashtable of "Section__Key" settings. Nothing secret lives in this
# file: the SQL login comes from %USERPROFILE%\.solomate\azure-sql.txt and the signing
# keys are generated once into %USERPROFILE%\.solomate\azure-app-keys.txt (both stay on
# the deploying machine, never in git).
#
#   $s = & local-dev\azure-hosted-settings.ps1 -FilesRoot 'D:\home\data\solomate'
#
# Emails carry a 6-digit code by default. Pass -EmailLinkOrigin https://<app>.azurewebsites.net
# only to send sign-up and recovery links instead (see README).
#
# The host runs in Development mode because JWT and every module are approved only for
# Development; HostedDeployment__SqlServer lets the module guards accept the one Azure SQL server.
param(
    [string] $EmailLinkOrigin = '',
    [Parameter(Mandatory)] [string] $FilesRoot,
    [string] $BlocklistPath = (Join-Path $FilesRoot 'password-blocklist.txt'),
    [string[]] $CorsOrigins = @()
)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:USERPROFILE '.solomate'

function Read-KeyValueFile([string] $path) {
    $map = @{}
    Get-Content $path | Where-Object { $_ -match '=' } | ForEach-Object { $k, $v = $_ -split '=', 2; $map[$k.Trim()] = $v.Trim() }
    $map
}
function New-Key([int] $bytes) {
    $b = New-Object byte[] $bytes
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    [Convert]::ToBase64String($b)
}

$sqlFile = Join-Path $dir 'azure-sql.txt'
if (-not (Test-Path $sqlFile)) { throw "Missing $sqlFile (server=, user=, password=)." }
$sql = Read-KeyValueFile $sqlFile
$host_ = "$($sql.server).database.windows.net"
$dataSource = "tcp:$host_,1433"

$keyFile = Join-Path $dir 'azure-app-keys.txt'
if (-not (Test-Path $keyFile)) {
    @("jwt=$(New-Key 64)", "otp=$(New-Key 32)", "cursor=$(New-Key 32)") | Set-Content -Encoding utf8 $keyFile
}
$keys = Read-KeyValueFile $keyFile

# The guards pin the database identity, so read it from the live database.
$env:SQLCMDPASSWORD = $sql.password
$row = sqlcmd -S $dataSource -d SoloMate -U $sql.user -h -1 -W -s '|' -l 60 -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), physical_database_name FROM sys.databases WHERE database_id = DB_ID()" |
    Where-Object { $_ -match '\|' } | Select-Object -First 1
Remove-Item Env:SQLCMDPASSWORD
if (-not $row) { throw "Could not read the identity of SoloMate on $host_ (firewall?)." }
$serverName, $dbGuid = $row.Split('|') | ForEach-Object { $_.Trim() }

$s = [ordered]@{}
$s['ASPNETCORE_ENVIRONMENT'] = 'Development'
$s['ConnectionStrings__SoloMate'] = "Server=$dataSource;Database=SoloMate;User ID=$($sql.user);Password=$($sql.password);Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
$s['HostedDeployment__SqlServer'] = $host_
$s['LocalRuntime__DatabaseName'] = 'SoloMate'

$i = 0; foreach ($o in $CorsOrigins) { $s["Cors__AllowedOrigins__$i"] = $o; $i++ }

$s['Jwt__Enabled'] = 'true'
$s['Jwt__Issuer'] = 'solomate-hosted'
$s['Jwt__Audience'] = 'solomate-hosted-api'
$s['Jwt__SigningKey'] = $keys.jwt
$s['Authentication__ApiEnabled'] = 'true'
$s['Authentication__Otp__SecretKeyBase64'] = $keys.otp
$s['Authentication__PasswordBlocklistPath'] = $BlocklistPath
$s['Authentication__CompromisedPasswords__SkipInDevelopment'] = 'true'
if ($EmailLinkOrigin) { $s['Authentication__Email__PublicOrigin'] = $EmailLinkOrigin }

$gmailFile = Join-Path $dir 'gmail-smtp.xml'
if (Test-Path $gmailFile) {
    $gmail = Import-Clixml $gmailFile
    $s['Authentication__Email__Smtp__Host'] = 'smtp.gmail.com'
    $s['Authentication__Email__Smtp__Port'] = '587'
    $s['Authentication__Email__Smtp__EnableSsl'] = 'true'
    $s['Authentication__Email__Smtp__UserName'] = $gmail.UserName
    $s['Authentication__Email__Smtp__Password'] = ($gmail.GetNetworkCredential().Password -replace '\s', '')
    $s['Authentication__Email__Smtp__FromAddress'] = $gmail.UserName
    $s['Authentication__Email__Smtp__FromName'] = 'SoloMate'
}

# Moderate public rate limits (the module requires the full rule set).
$n = 0
foreach ($op in 'Registration','Login','VerifyEmailOtp','ResendOtp','ForgotPassword','VerifyRecoveryOtp','ResetPassword','RefreshToken','GoogleSignIn','Logout') {
    foreach ($dim in 'Account','Destination','SessionFamily','IpAddress') {
        $s["Authentication__RateLimits__${n}__Operation"] = $op
        $s["Authentication__RateLimits__${n}__Dimension"] = $dim
        $s["Authentication__RateLimits__${n}__PermitLimit"] = '60'
        $s["Authentication__RateLimits__${n}__Window"] = '00:01:00'
        $n++
    }
}

$s['TripPlanning__Enabled'] = 'true'
$s['TripPlanning__ApprovedDatabaseName'] = 'SoloMate'
$s['TripPlanning__ApprovedDatabaseServer'] = $host_
$s['TripPlanning__ApprovedDatabaseGuid'] = $dbGuid

$s['Administration__Enabled'] = 'true'
$s['Administration__RestorationProvenanceApproved'] = 'true'   # admins can reactivate suspended travelers
$s['Administration__ApprovedDatabase__DataSource'] = $dataSource
$s['Administration__ApprovedDatabase__ServerName'] = $serverName
$s['Administration__ApprovedDatabase__DatabaseName'] = 'SoloMate'
$s['Administration__ApprovedDatabase__DatabaseGuid'] = $dbGuid
$j = 0
foreach ($slug in 'local-demo','food','local-guide','new-places','festivals-events','culture-heritage','adventure-outdoors','wildlife-safari','*') {  # '*' = admins may activate categories they create
    $s["Administration__ApprovedCategorySlugs__$j"] = $slug; $j++
}
$s['Administration__ApprovedReportOrigins__0'] = 'LocalDemo'
$s['Administration__ApprovedReportOrigins__1'] = 'ConnectMe'   # reports travelers send from the app

$s['HelpMe__Enabled'] = 'true'
$s['HelpMe__Categories__0'] = 'DIRECTIONS'; $s['HelpMe__Categories__1'] = 'TRANSPORT'; $s['HelpMe__Categories__2'] = 'LANGUAGE'
$s['HelpMe__Urgencies__0'] = 'NORMAL'; $s['HelpMe__Urgencies__1'] = 'URGENT'
$s['HelpMe__MatchingWorker__Enabled'] = 'true'   # without it only the first search round runs
$s['HelpMe__Matching__SearchRadiiKm__0'] = '5'; $s['HelpMe__Matching__SearchRadiiKm__1'] = '20'; $s['HelpMe__Matching__SearchRadiiKm__2'] = '40'

$s['HomeProfileSettingsDemo__Enabled'] = 'true'
$s['ConnectMe__Enabled'] = 'true'
$s['ConnectMe__CursorSigningKey'] = $keys.cursor
$s['ConnectMe__SignalR__Enabled'] = 'true'
$s['ConnectMe__Attachments__MaxImageBytes'] = '5242880'
$s['ConnectMe__Attachments__MaxPdfBytes'] = '10485760'
$s['ConnectMe__Attachments__MaxUnsentPerHour'] = '20'

$s['ServiceProviders__Enabled'] = 'true'
$s['ServiceProviders__ApprovedDatabase__DataSource'] = $dataSource
$s['ServiceProviders__ApprovedDatabase__ServerName'] = $serverName
$s['ServiceProviders__ApprovedDatabase__DatabaseGuid'] = $dbGuid
$s['ServiceProviders__Uploads__MaxMediaBytes'] = '5242880'
$s['ServiceProviders__Uploads__MaxDocumentBytes'] = '10485760'
$s['ServiceProviders__Uploads__MediaContentTypes__0'] = 'image/png'
$s['ServiceProviders__Uploads__MediaContentTypes__1'] = 'image/jpeg'
$s['ServiceProviders__Uploads__MediaContentTypes__2'] = 'image/webp'
$s['ServiceProviders__Uploads__DocumentContentTypes__0'] = 'application/pdf'
$s['ServiceProviders__Uploads__DocumentContentTypes__1'] = 'image/png'
$s['ServiceProviders__Uploads__DocumentTypes__0'] = 'BUSINESS_REGISTRATION'
$s['ServiceProviders__Uploads__MaxMediaPerListing'] = '10'
$s['ServiceProviders__Uploads__RequireMalwareScan'] = 'false'
$s['ServiceProviders__Uploads__LocalDirectory'] = Join-Path $FilesRoot 'provider-files'
$s['ProfilePhotos__LocalDirectory'] = Join-Path $FilesRoot 'profile-photos'

$mapsKeyFile = Join-Path $dir 'google-maps-key.txt'
if (Test-Path $mapsKeyFile) {
    $s['GoogleMaps__ApiKey'] = (Get-Content $mapsKeyFile -Raw).Trim()
    $s['GoogleMaps__Routes__Enabled'] = 'true'
    $s['GoogleMaps__Places__Enabled'] = 'true'
    $s['ConnectMe__MeetingRoutes__Enabled'] = 'true'
}

$s['PackChecker__Enabled'] = 'true'
$s['Notifications__ApiEnabled'] = 'true'
$s['Notifications__Enabled'] = 'true'
$s['Notifications__ConnectMeProducerEnabled'] = 'true'
$s['Notifications__HelpMeProducerEnabled'] = 'true'
$s['Notifications__Worker__Enabled'] = 'true'
$s['Notifications__Worker__PollSeconds'] = '5'
$s['Notifications__Worker__BatchSize'] = '50'

$s
