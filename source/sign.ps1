# The update key. S50 only installs an update that was approved with it, so a stolen GitHub account is not enough.
#   pwsh -File source\sign.ps1 new            once: makes the key, asks for a passphrase, writes source\UpdateKey.cs
#   pwsh -File source\sign.ps1 check          is the key file here, and is this the right passphrase?
#   pwsh -File source\sign.ps1 sign 0.0.8     after GitHub published 0.0.8: approves it and pushes updates\0.0.8.sig
# Keep a copy of the key file and the passphrase. Without them no copy of S50 that is out there can update itself again.
param([Parameter(Mandatory)][ValidateSet('new', 'check', 'sign')][string]$Do, [string]$Version,
      [string]$KeyFile)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'run this with pwsh (PowerShell 7)' }
$root = Split-Path -Parent $PSScriptRoot
if (-not $KeyFile) {
    # best kept on a flash drive only: plug it in and it is found there
    $KeyFile = Join-Path $env:USERPROFILE 'S50 Key\s50-update-key.pem'
    if ($Do -ne 'new' -and -not (Test-Path -LiteralPath $KeyFile)) {
        $found = [IO.DriveInfo]::GetDrives() | Where-Object { $_.IsReady -and $_.Name -ne "$env:SystemDrive\" } | ForEach-Object { "$($_.Name)s50-update-key.pem", "$($_.Name)S50 Key\s50-update-key.pem" } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (-not $found) { throw 'the key was not found. Plug in the flash drive (the file in its top folder or in "S50 Key"), or pass -KeyFile <path>' }
        $KeyFile = $found
    }
    if ($Do -ne 'new') { "key: $KeyFile" }
}
$repo = (Get-Content (Join-Path $root 'app\update.json') -Raw | ConvertFrom-Json).repo
$code = Join-Path $PSScriptRoot 'UpdateKey.cs'
$sha = [Security.Cryptography.HashAlgorithmName]::SHA256; $pad = [Security.Cryptography.RSASignaturePadding]::Pkcs1
function Read-Pass([string]$ask) { [Net.NetworkCredential]::new('', (Read-Host $ask -AsSecureString)).Password }
function Get-Modulus($rsa) { [Convert]::ToBase64String($rsa.ExportParameters($false).Modulus) }

if ($Do -eq 'new') {
    if (Test-Path -LiteralPath $KeyFile) { throw "there is a key already: $KeyFile" }
    if ([IO.File]::ReadAllText($code) -notmatch 'Modulus = ""') { throw 'S50 has a key already. A new one would lock out every copy that is out there' }
    'Choose a passphrase of 12 characters or more. It is not shown while you type, and nobody can recover it.'
    $pass = Read-Pass 'Passphrase'
    if ($pass.Length -lt 12) { throw 'too short, nothing was made' }
    if ($pass -cne (Read-Pass 'Again')) { throw 'the two are different, nothing was made' }
    $rsa = [Security.Cryptography.RSA]::Create(3072)
    $pbe = [Security.Cryptography.PbeParameters]::new('Aes256Cbc', $sha, 600000)
    New-Item -ItemType Directory -Force (Split-Path -Parent $KeyFile) | Out-Null
    [IO.File]::WriteAllText($KeyFile, $rsa.ExportEncryptedPkcs8PrivateKeyPem($pass, $pbe))
    $again = [Security.Cryptography.RSA]::Create(); $again.ImportFromEncryptedPem([IO.File]::ReadAllText($KeyFile), $pass)
    if ((Get-Modulus $again) -ne (Get-Modulus $rsa)) { throw 'the saved key could not be read back' }
    [IO.File]::WriteAllText($code, [IO.File]::ReadAllText($code).Replace('Modulus = ""', 'Modulus = "' + (Get-Modulus $rsa) + '"'))
    "Done. The key is in $KeyFile : move that file to a flash drive, better two, and keep the passphrase somewhere safe."
    return
}

if ($Do -eq 'check') {
    if (-not (Test-Path -LiteralPath $KeyFile)) { throw "no key at $KeyFile" }
    $rsa = [Security.Cryptography.RSA]::Create(); $rsa.ImportFromEncryptedPem([IO.File]::ReadAllText($KeyFile), (Read-Pass 'Passphrase'))
    if (-not [IO.File]::ReadAllText($code).Contains('"' + (Get-Modulus $rsa) + '"')) { throw 'this is not the key S50 knows' }
    'OK: the key file and the passphrase are right.'
    return
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'which version? for example: sign 0.0.8' }
if (-not (Test-Path -LiteralPath $KeyFile)) { throw "no key at $KeyFile" }
# the version on GitHub must come from the commit this PC tagged
$mine = git -C $root rev-parse "refs/tags/v$Version^{commit}" 2>$null
$theirs = ((git -C $root ls-remote origin "refs/tags/v$Version^{}") -split '\s')[0]
if (-not $mine -or $mine -ne $theirs) { throw "v$Version on GitHub is not the version made on this PC. Do not approve it" }
$name = "S50.Gaming.Center.Setup.$Version.exe"
$dir = Join-Path ([IO.Path]::GetTempPath()) ('s50-sign-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $dir | Out-Null
try {
    Invoke-WebRequest "https://github.com/$repo/releases/download/v$Version/$name" -OutFile (Join-Path $dir $name)
    $hash = (Get-FileHash (Join-Path $dir $name) -Algorithm SHA256).Hash.ToLowerInvariant()
} finally { Remove-Item -LiteralPath $dir -Recurse -Force }
"S50 $Version, commit $($mine.Substring(0, 7)), SHA-256 $hash"
$rsa = [Security.Cryptography.RSA]::Create()
$rsa.ImportFromEncryptedPem([IO.File]::ReadAllText($KeyFile), (Read-Pass 'Passphrase to approve this version'))
if (-not [IO.File]::ReadAllText($code).Contains('"' + (Get-Modulus $rsa) + '"')) { throw 'this is not the key S50 knows' }
$sig = $rsa.SignData([Text.Encoding]::ASCII.GetBytes("S50 Gaming Center`n$Version`n$hash"), $sha, $pad)
New-Item -ItemType Directory -Force (Join-Path $root 'updates') | Out-Null
[IO.File]::WriteAllText((Join-Path $root "updates\$Version.sig"), [Convert]::ToBase64String($sig) + "`n")
git -C $root add -- "updates/$Version.sig"
git -C $root commit -q -m "Approve $Version" -- "updates/$Version.sig"
git -C $root push -q origin HEAD:main
if ($LASTEXITCODE) { throw 'approved here, but the push failed: run git push' }
"Approved. S50 offers $Version within a few minutes."