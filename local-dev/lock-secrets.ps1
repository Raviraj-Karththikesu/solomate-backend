# PROJECT LEAD ONLY: packs the development keys from %USERPROFILE%\.solomate into the encrypted
# local-dev\secrets.enc, which is safe to commit (unreadable without the team password).
#   powershell -ExecutionPolicy Bypass -File local-dev\lock-secrets.ps1
# Run it again whenever a key changes, then commit secrets.enc.
#
# Reads (each one optional):
#   gmail-smtp.xml               Gmail address + App Password (Export-Clixml on this PC)
#   resend-api-key.txt           Resend API key
#   google-maps-key.txt          server key (backend routing / places)
#   google-maps-client-key.txt   Maps JavaScript key (Flutter web)
#   google-maps-android-key.txt  Maps SDK for Android key
# Team password: %USERPROFILE%\.solomate\team-password.txt if it exists, otherwise you are asked
# (-NewPassword creates a fresh random one and saves it to that file). Share it with the team by
# a private channel - never in git, an issue or a pull request.
param([switch]$NewPassword)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'secrets-crypto.ps1')
$dir = Join-Path $env:USERPROFILE '.solomate'
$passwordFile = Join-Path $dir 'team-password.txt'

function Read-KeyFile($name) {
    $path = Join-Path $dir $name
    if (Test-Path $path) { $v = (Get-Content $path -Raw).Trim(); if ($v) { return $v } }
    $null
}

$values = [ordered]@{}
$gmailFile = Join-Path $dir 'gmail-smtp.xml'
if (Test-Path $gmailFile) {
    $gmail = Import-Clixml $gmailFile
    $values.gmailUser = $gmail.UserName
    $values.gmailAppPassword = ($gmail.GetNetworkCredential().Password -replace '\s', '')
}
foreach ($pair in @(@('resendApiKey', 'resend-api-key.txt'), @('mapsServerKey', 'google-maps-key.txt'),
                    @('mapsClientKey', 'google-maps-client-key.txt'), @('mapsAndroidKey', 'google-maps-android-key.txt'))) {
    $v = Read-KeyFile $pair[1]
    if ($v) { $values[$pair[0]] = $v }
}
if ($values.Count -eq 0) { throw "No keys found in $dir." }

if ($NewPassword) {
    $bytes = New-Object byte[] 18
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $password = ([Convert]::ToBase64String($bytes) -replace '[+/=]', 'x')
    New-Item -ItemType Directory -Force $dir | Out-Null
    Set-Content -Path $passwordFile -Value $password -NoNewline -Encoding ascii
    Write-Host "New team password saved to $passwordFile"
} elseif (Test-Path $passwordFile) {
    $password = (Get-Content $passwordFile -Raw).Trim()
} else {
    $password = ConvertTo-PlainText (Read-Host 'Team password (12+ characters)' -AsSecureString)
    if ($password.Length -lt 12) { throw 'Use at least 12 characters.' }
    $again = ConvertTo-PlainText (Read-Host 'Same password again' -AsSecureString)
    if ($again -ne $password) { throw 'The passwords do not match.' }
}

$out = Join-Path $PSScriptRoot 'secrets.enc'
[IO.File]::WriteAllText($out, (Protect-SolomateSecrets ([hashtable]$values) $password), (New-Object Text.UTF8Encoding $false))
Write-Host "Encrypted $($values.Count) values into $out ($(@($values.Keys) -join ', '))." -ForegroundColor Green
Write-Host 'Commit local-dev\secrets.enc. Teammates run local-dev\unlock-secrets.ps1 (or setup.ps1) with the team password.'
