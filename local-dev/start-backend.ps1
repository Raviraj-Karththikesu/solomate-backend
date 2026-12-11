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
#
# Visual Studio (F5): run once with -SaveForVisualStudio. It saves these same settings as .NET
# user-secrets (%APPDATA%\Microsoft\UserSecrets, outside git) and the JWT key as a Windows user
# environment variable, then exits. Restart Visual Studio, pick the "https" profile, press F5.
# Directory.Build.targets keeps the LocalDB identity current before every Visual Studio build.
# Run it again after a git pull with new migrations, or when keys change.
param(
    [string]$Database = 'SoloMate_Local',
    [ValidateSet('', 'SendGrid', 'Gmail', 'Resend', 'Mailpit')][string]$Email = '',
    [switch]$SaveForVisualStudio
)

$ErrorActionPreference = 'Stop'
# Settings this script adds to the environment are found by comparing with this snapshot.
$envBefore = @{}
Get-ChildItem env: | ForEach-Object { $envBefore[$_.Name] = $_.Value }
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
    $Email = if ($env:SENDGRID_API_KEY) { 'SendGrid' } elseif (Test-Path $gmailFile) { 'Gmail' } elseif (Test-Path $resendKeyFile) { 'Resend' } else { 'Mailpit' }
}
# Verification and password-reset emails carry a 6-digit code the traveler types into the app.
# Email links are opt-in: set Authentication__Email__PublicOrigin to an HTTPS origin the phone can
# open (https://localhost only works in a browser on this PC, so it is not the default).
if ($Email -eq 'SendGrid') {
    if (-not $env:SENDGRID_API_KEY -or -not $env:SENDGRID_FROM_EMAIL) { throw 'Set SENDGRID_API_KEY and SENDGRID_FROM_EMAIL (a verified sender).' }
    $env:Authentication__Email__Smtp__Host = 'smtp.sendgrid.net'
    $env:Authentication__Email__Smtp__Port = '587'
    $env:Authentication__Email__Smtp__EnableSsl = 'true'
    $env:Authentication__Email__Smtp__UserName = 'apikey'
    $env:Authentication__Email__Smtp__Password = $env:SENDGRID_API_KEY
    $env:Authentication__Email__Smtp__FromAddress = $env:SENDGRID_FROM_EMAIL
    $env:Authentication__Email__Smtp__FromName = 'SoloMate'
} elseif ($Email -eq 'Gmail') {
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
$env:Administration__RestorationProvenanceApproved = 'true'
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
$env:Administration__ApprovedCategorySlugs__8 = '*'  # admins may activate categories they create
$env:Administration__ApprovedReportOrigins__0 = 'LocalDemo'
$env:Administration__ApprovedReportOrigins__1 = 'ConnectMe'  # reports travelers send from the app
$env:HelpMe__Enabled = 'true'
$env:HelpMe__Categories__0 = 'DIRECTIONS'; $env:HelpMe__Categories__1 = 'TRANSPORT'; $env:HelpMe__Categories__2 = 'LANGUAGE'
$env:HelpMe__Urgencies__0 = 'NORMAL'; $env:HelpMe__Urgencies__1 = 'URGENT'
# Without the worker only the first (smallest) search round ever runs.
$env:HelpMe__MatchingWorker__Enabled = 'true'
# Search widens round by round: 5 km, then 20 km, then 40 km.
$env:HelpMe__Matching__SearchRadiiKm__0 = '5'; $env:HelpMe__Matching__SearchRadiiKm__1 = '20'; $env:HelpMe__Matching__SearchRadiiKm__2 = '40'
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
# Development-only local disk for traveler profile pictures (api/v1/me/profile/photo).
$env:ProfilePhotos__LocalDirectory = Join-Path $dir 'profile-photos'
$mapsKeyFile = Join-Path $dir 'google-maps-key.txt'
if (Test-Path $mapsKeyFile) {
    $env:GoogleMaps__ApiKey = (Get-Content $mapsKeyFile -Raw).Trim()
    $env:GoogleMaps__Routes__Enabled = 'true'
    $env:GoogleMaps__Places__Enabled = 'true'
    $env:GoogleMaps__IPv4Only = 'true'
    # Connect Me: directions to an accepted meeting point.
    $env:ConnectMe__MeetingRoutes__Enabled = 'true'
    Write-Host 'Google Maps routing and place discovery: ON'
} else {
    Write-Host 'Google Maps routing and place discovery: OFF (optional: %USERPROFILE%\.solomate\google-maps-key.txt)'
}
# Pack Checker: travelers' packing lists synced from the app (api/v1/me/pack-checker).
$env:PackChecker__Enabled = 'true'
$env:Notifications__ApiEnabled = 'true'
$env:Notifications__Enabled = 'true'
$env:Notifications__HelpMeProducerEnabled = 'true'
$env:Notifications__Worker__Enabled = 'true'
$env:Notifications__Worker__PollSeconds = '2'
$env:Notifications__Worker__BatchSize = '50'

Write-Host "Database: $db   API: https://localhost:7120/swagger"
Set-Location $repo

if ($SaveForVisualStudio) {
    $project = Join-Path $repo 'Solo_Mate-backend.csproj'
    $match = Select-String -Path $project -Pattern '<UserSecretsId>([^<]+)</UserSecretsId>' | Select-Object -First 1
    if (-not $match) { throw "No UserSecretsId in $project." }
    # Every "Section__Key" variable set above, as "Section:Key" (the user-secrets form).
    $settings = [ordered]@{}
    Get-ChildItem env: | Where-Object { $_.Name -like '*__*' -and $envBefore[$_.Name] -ne $_.Value } |
        Sort-Object Name | ForEach-Object { $settings[($_.Name -replace '__', ':')] = $_.Value }
    # The backend accepts the JWT signing key only from an environment variable (JwtSettings.cs).
    $settings.Remove('Jwt:SigningKey')
    if ($env:Authentication__Email__PublicOrigin) {
        $settings['Authentication:Email:PublicOrigin'] = $env:Authentication__Email__PublicOrigin
    }
    [Environment]::SetEnvironmentVariable('Jwt__SigningKey', $env:Jwt__SigningKey, 'User')
    $secretsDir = Join-Path $env:APPDATA "Microsoft\UserSecrets\$($match.Matches[0].Groups[1].Value)"
    New-Item -ItemType Directory -Force $secretsDir | Out-Null
    $file = Join-Path $secretsDir 'secrets.json'
    [IO.File]::WriteAllText($file, ($settings | ConvertTo-Json -Depth 2), (New-Object Text.UTF8Encoding $false))
    Write-Host ''
    Write-Host "Saved $($settings.Count) settings for Visual Studio ($file)" -ForegroundColor Green
    Write-Host 'and the JWT key as the Windows user environment variable Jwt__SigningKey.'
    Write-Host 'Close and reopen Visual Studio once, open Solo_Mate-backend.slnx, pick "https", press F5.'
    if ($Email -eq 'Mailpit') { Write-Host 'Emails go to Mailpit: keep it running (http://localhost:8025).' }
    return
}

dotnet run --project Solo_Mate-backend.csproj --launch-profile https
