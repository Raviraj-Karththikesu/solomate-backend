# Unpacks the team's development keys from local-dev\secrets.enc into %USERPROFILE%\.solomate
# (outside git), where start-backend / start-flutter-* pick them up:
#   real verification emails through Gmail, Google Maps routing, web and Android maps.
#   powershell -ExecutionPolicy Bypass -File local-dev\unlock-secrets.ps1
# Asks for the team password (from the project lead) once. setup.ps1 offers this automatically.
# Without it everything still runs: emails go to the local Mailpit inbox and maps use OpenStreetMap.
param([switch]$Force)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'secrets-crypto.ps1')
$enc = Join-Path $PSScriptRoot 'secrets.enc'
if (-not (Test-Path $enc)) { throw "$enc not found (git pull?)." }
$dir = Join-Path $env:USERPROFILE '.solomate'
New-Item -ItemType Directory -Force $dir | Out-Null
$passwordFile = Join-Path $dir 'team-password.txt'

$password = if ($env:SOLOMATE_TEAM_PASSWORD) { $env:SOLOMATE_TEAM_PASSWORD }
            elseif (Test-Path $passwordFile) { (Get-Content $passwordFile -Raw).Trim() }
            else { ConvertTo-PlainText (Read-Host 'Team password (ask the project lead)' -AsSecureString) }
$values = Unprotect-SolomateSecrets (Get-Content $enc -Raw) $password

function Write-KeyFile($name, $value) {
    if (-not $value) { return }
    $path = Join-Path $dir $name
    if ((Test-Path $path) -and -not $Force) { Write-Host "  kept your own $name (use -Force to replace)"; return }
    Set-Content -Path $path -Value $value -NoNewline -Encoding ascii
    Write-Host "  $name"
}

Write-Host "Writing keys to $dir :"
if ($values.gmailUser -and $values.gmailAppPassword) {
    $gmailFile = Join-Path $dir 'gmail-smtp.xml'
    if ((Test-Path $gmailFile) -and -not $Force) {
        Write-Host '  kept your own gmail-smtp.xml (use -Force to replace)'
    } else {
        # Export-Clixml encrypts the password for this Windows user only (DPAPI).
        $secure = ConvertTo-SecureString $values.gmailAppPassword -AsPlainText -Force
        New-Object Management.Automation.PSCredential($values.gmailUser, $secure) | Export-Clixml $gmailFile
        Write-Host '  gmail-smtp.xml (verification emails sent through Gmail)'
    }
}
Write-KeyFile 'resend-api-key.txt' $values.resendApiKey
Write-KeyFile 'google-maps-key.txt' $values.mapsServerKey
Write-KeyFile 'google-maps-client-key.txt' $values.mapsClientKey
Write-KeyFile 'google-maps-android-key.txt' $values.mapsAndroidKey

# Remember the password on this PC so a later unlock (after the lead updates keys) asks nothing.
if (-not (Test-Path $passwordFile)) { Set-Content -Path $passwordFile -Value $password -NoNewline -Encoding ascii }
Write-Host 'Done. Restart the backend if it is running.' -ForegroundColor Green
