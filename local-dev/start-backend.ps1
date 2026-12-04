# Starts the SoloMate backend locally (Development) with every module on.
#   cd solomate-backend
#   powershell -ExecutionPolicy Bypass -File local-dev\start-backend.ps1
# Run local-dev\setup.ps1 once first. Leave this window open while you use the app.
#
# URLs: https://localhost:7120/swagger  (also http://localhost:5237)
# Secrets (JWT, OTP, cursor keys) are generated fresh on every start and live only in this process,
# so every restart signs everyone out - just sign in again.
#
# Verification / password-reset emails:
#   Mailpit (default) - caught locally, read them at http://localhost:8025 (started for you).
#   Gmail             - real delivery, if %USERPROFILE%\.solomate\gmail-smtp.xml exists (your own Gmail + App Password):
#                         Get-Credential -Message 'Gmail address + App Password' | Export-Clixml "$env:USERPROFILE\.solomate\gmail-smtp.xml"
# Google Maps routing (optional): put a key in %USERPROFILE%\.solomate\google-maps-key.txt. Without it,
# route estimates say "unavailable" and everything else works.
param(
    [string]$Database = 'SoloMate_Local',
    [ValidateSet('', 'Gmail', 'Resend', 'Mailpit')][string]$Email = ''
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$db = $Database
$server = '(localdb)\MSSQLLocalDB'
$dir = Join-Path $env:USERPROFILE '.solomate'
New-Item -ItemType Directory -Force $dir | Out-Null

function New-Key([int]$bytes) {
    $b = New-Object byte[] $bytes
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    [Convert]::ToBase64String($b)
}

# The module guards check the database identity, so read it. LocalDB can be slow to wake up.
sqllocaldb start MSSQLLocalDB | Out-Null
$row = $null
foreach ($attempt in 1..3) {
    $identity = sqlcmd -S $server -E -d $db -h -1 -W -s '|' -l 30 -Q "SET NOCOUNT ON; SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), database_guid FROM sys.database_recovery_status WHERE database_id = DB_ID()" 2>$null
    $row = $identity | Where-Object { $_ -match '\|' } | Select-Object -First 1
    if ($row) { break }
    Write-Host "LocalDB not answering yet (attempt $attempt of 3), retrying..."
    Start-Sleep -Seconds 3
}
if (-not $row) { throw "Could not reach database $db on $server. Did you run local-dev\setup.ps1? Otherwise try: sqllocaldb stop MSSQLLocalDB -k; sqllocaldb start MSSQLLocalDB" }
$parts = $row.Split('|')
$serverName = $parts[0].Trim(); $dbGuid = $parts[1].Trim()

# New migrations from "git pull" are applied here, so nobody has to remember a separate step.
& (Join-Path $PSScriptRoot 'update-database.ps1') -Database $db -Server $server

$blocklist = Join-Path $env:TEMP 'solomate-local-blocklist.txt'
Set-Content -Path $blocklist -Encoding utf8 -Value @('passwordpassword1', '123456789012345', 'solomatesolomate')

$env:ASPNETCORE_ENVIRONMENT = 'Development'
# Angular (4200) and the Flutter web build (8080).
$env:Cors__AllowedOrigins__0 = 'http://localhost:4200'
$env:Cors__AllowedOrigins__1 = 'http://localhost:8080'
Set-Item 'env:Logging__LogLevel__Microsoft.EntityFrameworkCore' 'Warning'
$env:ConnectionStrings__SoloMate = "Server=$server;Database=$db;Trusted_Connection=True;TrustServerCertificate=True"
$env:Jwt__Enabled = 'true'
$env:Jwt__Issuer = 'solomate-local'
$env:Jwt__Audience = 'solomate-local-api'
$env:Jwt__SigningKey = New-Key 64
$env:Authentication__ApiEnabled = 'true'
$env:Authentication__Otp__SecretKeyBase64 = New-Key 32
$env:Authentication__PasswordBlocklistPath = $blocklist

$gmailFile = Join-Path $dir 'gmail-smtp.xml'
$resendKeyFile = Join-Path $dir 'resend-api-key.txt'
if (-not $Email) {
    $Email = if (Test-Path $gmailFile) { 'Gmail' } elseif (Test-Path $resendKeyFile) { 'Resend' } else { 'Mailpit' }
}
if ($Email -eq 'Gmail') {
    if (-not (Test-Path $gmailFile)) { throw "Missing $gmailFile. See the Get-Credential command at the top of this script." }
    $gmail = Import-Clixml $gmailFile
    $env:Authentication__Email__Smtp__Host = 'smtp.gmail.com'
    $env:Authentication__Email__Smtp__Port = '587'
    $env:Authentication__Email__Smtp__EnableSsl = 'true'
    $env:Authentication__Email__Smtp__UserName = $gmail.UserName
    $env:Authentication__Email__Smtp__Password = ($gmail.GetNetworkCredential().Password -replace '\s', '')
    $env:Authentication__Email__Smtp__FromAddress = $gmail.UserName
    $env:Authentication__Email__Smtp__FromName = 'SoloMate'
    Write-Host "Email: Gmail SMTP (from $($gmail.UserName))"
} elseif ($Email -eq 'Resend') {
    $env:Authentication__Email__Resend__ApiKey = (Get-Content $resendKeyFile -Raw).Trim()
    $env:Authentication__Email__Resend__FromAddress = 'onboarding@resend.dev'
    $env:Authentication__Email__Resend__FromName = 'SoloMate'
    Write-Host 'Email: Resend (from onboarding@resend.dev)'
} else {
    $env:Authentication__Email__Smtp__Host = '127.0.0.1'
    $env:Authentication__Email__Smtp__Port = '1025'
    $env:Authentication__Email__Smtp__FromAddress = 'no-reply@solomate.local'
    $env:Authentication__Email__Smtp__FromName = 'SoloMate (local)'
    $env:Authentication__Email__Smtp__EnableSsl = 'false'
    $listening = Get-NetTCPConnection -LocalPort 1025 -State Listen -ErrorAction SilentlyContinue
    if (-not $listening) {
        if (Get-Command mailpit -ErrorAction SilentlyContinue) {
            Start-Process mailpit -ArgumentList '--listen 127.0.0.1:8025 --smtp 127.0.0.1:1025 --smtp-auth-allow-insecure' -WindowStyle Minimized
            Write-Host 'Mailpit started (minimized window).'
        } else {
            Write-Host 'WARNING: Mailpit is not installed, so verification codes cannot be read. Run: winget install axllent.mailpit' -ForegroundColor Yellow
        }
    }
    Write-Host 'Email: Mailpit - open http://localhost:8025 to read verification codes'
}
# No approved breach-corpus source exists yet; Development-only opt-out.
$env:Authentication__CompromisedPasswords__SkipInDevelopment = 'true'
# Generous local rate limits so testing never locks you out.
$n = 0
foreach ($op in 'Registration','Login','VerifyEmailOtp','ResendOtp','ForgotPassword','VerifyRecoveryOtp','ResetPassword','RefreshToken','GoogleSignIn','Logout') {
    foreach ($dim in 'Account','Destination','SessionFamily','IpAddress') {
        Set-Item "env:Authentication__RateLimits__${n}__Operation" $op
        Set-Item "env:Authentication__RateLimits__${n}__Dimension" $dim
        Set-Item "env:Authentication__RateLimits__${n}__PermitLimit" '10000'
        Set-Item "env:Authentication__RateLimits__${n}__Window" '00:01:00'
        $n++
    }
}
$env:TripPlanning__Enabled = 'true'
$env:TripPlanning__ApprovedDatabaseName = $db
$env:TripPlanning__ApprovedDatabaseServer = $server
$env:TripPlanning__ApprovedDatabaseGuid = $dbGuid
$env:Administration__Enabled = 'true'
$env:Administration__RestorationProvenanceApproved = 'false'
$env:Administration__ApprovedDatabase__DataSource = $server
$env:Administration__ApprovedDatabase__ServerName = $serverName
$env:Administration__ApprovedDatabase__DatabaseName = $db
$env:Administration__ApprovedDatabase__DatabaseGuid = $dbGuid
$env:Administration__ApprovedCategorySlugs__0 = 'local-demo'
$env:Administration__ApprovedCategorySlugs__1 = 'food'
$env:Administration__ApprovedCategorySlugs__2 = 'local-guide'
$env:Administration__ApprovedCategorySlugs__3 = 'new-places'
$env:Administration__ApprovedCategorySlugs__4 = 'festivals-events'
$env:Administration__ApprovedCategorySlugs__5 = 'culture-heritage'
$env:Administration__ApprovedCategorySlugs__6 = 'adventure-outdoors'
$env:Administration__ApprovedCategorySlugs__7 = 'wildlife-safari'
$env:Administration__ApprovedReportOrigins__0 = 'LocalDemo'
$env:HelpMe__Enabled = 'true'
$env:HelpMe__Categories__0 = 'DIRECTIONS'; $env:HelpMe__Categories__1 = 'TRANSPORT'; $env:HelpMe__Categories__2 = 'LANGUAGE'
$env:HelpMe__Urgencies__0 = 'NORMAL'; $env:HelpMe__Urgencies__1 = 'URGENT'
# Every traveler module on this one local database (Development-only guard override).
$env:LocalRuntime__DatabaseName = $db
$env:HomeProfileSettingsDemo__Enabled = 'true'
$env:ConnectMe__Enabled = 'true'
$env:ConnectMe__CursorSigningKey = New-Key 32
$env:ConnectMe__SignalR__Enabled = 'true'
# Chat photo and PDF attachments (5 MB photos, 10 MB PDFs).
$env:ConnectMe__Attachments__MaxImageBytes = '5242880'
$env:ConnectMe__Attachments__MaxPdfBytes = '10485760'
$env:ConnectMe__Attachments__MaxUnsentPerHour = '20'
$env:Notifications__ConnectMeProducerEnabled = 'true'
$env:ServiceProviders__Enabled = 'true'
$env:ServiceProviders__ApprovedDatabase__DataSource = $server
$env:ServiceProviders__ApprovedDatabase__ServerName = $serverName
$env:ServiceProviders__ApprovedDatabase__DatabaseGuid = $dbGuid
$env:ServiceProviders__Uploads__MaxMediaBytes = '5242880'
$env:ServiceProviders__Uploads__MaxDocumentBytes = '10485760'
$env:ServiceProviders__Uploads__MediaContentTypes__0 = 'image/png'
$env:ServiceProviders__Uploads__MediaContentTypes__1 = 'image/jpeg'
$env:ServiceProviders__Uploads__MediaContentTypes__2 = 'image/webp'
$env:ServiceProviders__Uploads__DocumentContentTypes__0 = 'application/pdf'
$env:ServiceProviders__Uploads__DocumentContentTypes__1 = 'image/png'
$env:ServiceProviders__Uploads__DocumentTypes__0 = 'BUSINESS_REGISTRATION'
$env:ServiceProviders__Uploads__MaxMediaPerListing = '10'
$env:ServiceProviders__Uploads__RequireMalwareScan = 'false'
# Development-only local disk for uploaded files (outside the repository).
$env:ServiceProviders__Uploads__LocalDirectory = Join-Path $dir 'provider-files'
$mapsKeyFile = Join-Path $dir 'google-maps-key.txt'
if (Test-Path $mapsKeyFile) {
    $env:GoogleMaps__ApiKey = (Get-Content $mapsKeyFile -Raw).Trim()
    $env:GoogleMaps__Routes__Enabled = 'true'
    Write-Host 'Google Maps routing: ON'
} else {
    Write-Host 'Google Maps routing: OFF (optional: %USERPROFILE%\.solomate\google-maps-key.txt)'
}
$env:Notifications__ApiEnabled = 'true'
$env:Notifications__Enabled = 'true'
$env:Notifications__HelpMeProducerEnabled = 'true'
$env:Notifications__Worker__Enabled = 'true'
$env:Notifications__Worker__PollSeconds = '2'
$env:Notifications__Worker__BatchSize = '50'

Write-Host "Database: $db   API: https://localhost:7120/swagger"
Set-Location $repo
dotnet run --project Solo_Mate-backend.csproj --launch-profile https
