# Shared helpers for local-dev\secrets.enc (dot-sourced by lock-secrets.ps1 and unlock-secrets.ps1).
#
# secrets.enc is JSON: the team's development keys (Gmail App Password, Resend key, Google Maps keys)
# encrypted with AES-256-CBC, key derived from the team password with PBKDF2-SHA256 (200,000 rounds),
# and protected against tampering with HMAC-SHA256 (encrypt-then-MAC). Without the team password the
# file is unreadable. Works in Windows PowerShell 5.1 and PowerShell 7.

$script:SecretsFormat = 'solomate-secrets-v1'
$script:SecretsIterations = 200000

function ConvertTo-PlainText([Security.SecureString]$secure) {
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

function Get-SecretsKeys([string]$password, [byte[]]$salt, [int]$iterations) {
    $kdf = New-Object Security.Cryptography.Rfc2898DeriveBytes($password, $salt, $iterations, [Security.Cryptography.HashAlgorithmName]::SHA256)
    try { $bytes = $kdf.GetBytes(64) } finally { $kdf.Dispose() }
    @{ Enc = $bytes[0..31]; Mac = $bytes[32..63] }
}

function Get-SecretsMac([byte[]]$macKey, [byte[]]$salt, [byte[]]$iv, [byte[]]$data) {
    $hmac = New-Object Security.Cryptography.HMACSHA256(, $macKey)
    try {
        $header = [Text.Encoding]::UTF8.GetBytes($script:SecretsFormat)
        $hmac.ComputeHash([byte[]]($header + $salt + $iv + $data))
    } finally { $hmac.Dispose() }
}

function Protect-SolomateSecrets([hashtable]$values, [string]$password) {
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $salt = New-Object byte[] 16; $rng.GetBytes($salt)
    $keys = Get-SecretsKeys $password $salt $script:SecretsIterations
    $aes = [Security.Cryptography.Aes]::Create()
    try {
        $aes.KeySize = 256; $aes.Mode = 'CBC'; $aes.Padding = 'PKCS7'
        $aes.Key = [byte[]]$keys.Enc; $aes.GenerateIV()
        $plain = [Text.Encoding]::UTF8.GetBytes(($values | ConvertTo-Json -Compress))
        $data = $aes.CreateEncryptor().TransformFinalBlock($plain, 0, $plain.Length)
        $iv = $aes.IV
    } finally { $aes.Dispose() }
    $mac = Get-SecretsMac ([byte[]]$keys.Mac) $salt $iv $data
    [ordered]@{
        format     = $script:SecretsFormat
        kdf        = 'PBKDF2-SHA256'
        iterations = $script:SecretsIterations
        salt       = [Convert]::ToBase64String($salt)
        iv         = [Convert]::ToBase64String($iv)
        data       = [Convert]::ToBase64String($data)
        mac        = [Convert]::ToBase64String($mac)
    } | ConvertTo-Json
}

function Unprotect-SolomateSecrets([string]$json, [string]$password) {
    $file = $json | ConvertFrom-Json
    if ($file.format -ne $script:SecretsFormat) { throw "Unknown secrets file format '$($file.format)'." }
    $salt = [Convert]::FromBase64String($file.salt)
    $iv = [Convert]::FromBase64String($file.iv)
    $data = [Convert]::FromBase64String($file.data)
    $keys = Get-SecretsKeys $password $salt ([int]$file.iterations)
    $expected = Get-SecretsMac ([byte[]]$keys.Mac) $salt $iv $data
    $actual = [Convert]::FromBase64String($file.mac)
    # Constant-time compare: a wrong password (or an edited file) fails here.
    $diff = $expected.Length -bxor $actual.Length
    for ($i = 0; $i -lt [Math]::Min($expected.Length, $actual.Length); $i++) { $diff = $diff -bor ($expected[$i] -bxor $actual[$i]) }
    if ($diff -ne 0) { throw 'Wrong team password (or secrets.enc was changed).' }
    $aes = [Security.Cryptography.Aes]::Create()
    try {
        $aes.KeySize = 256; $aes.Mode = 'CBC'; $aes.Padding = 'PKCS7'
        $aes.Key = [byte[]]$keys.Enc; $aes.IV = $iv
        $plain = $aes.CreateDecryptor().TransformFinalBlock($data, 0, $data.Length)
    } finally { $aes.Dispose() }
    [Text.Encoding]::UTF8.GetString($plain) | ConvertFrom-Json
}
