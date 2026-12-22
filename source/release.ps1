# Builds S50 and its Setup: release\S50.Gaming.Center.Setup.<version>.exe (needs Inno Setup 6, https://jrsoftware.org, and Microsoft C++).
# Pushing a tag v<version> runs this on GitHub and publishes the Setup. The version is App.Version in S50.cs.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
if (Get-Process 'S50' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $root 'app\S50.exe') }) { throw 'S50 is running from this folder: close it first from its icon next to the clock' }
$version = [regex]::Match([IO.File]::ReadAllText((Join-Path $here 'S50.cs')), 'Version = "(\d+\.\d+\.\d+)"').Groups[1].Value
if (-not $version) { throw 'no version found' }
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if ([IO.File]::ReadAllText((Join-Path $here 'UpdateKey.cs')) -match 'Modulus = ""') { throw 'no update key yet: pwsh -File source\sign.ps1 new' }
if (-not $iscc) { throw 'Inno Setup 6 is not installed' }
& (Join-Path $here 'build.ps1')
if (-not (Test-Path (Join-Path $root 'S50 Gaming Center.exe'))) { throw 'the launcher is missing: Microsoft C++ is needed' }
& $iscc /Q "/DVersion=$version" (Join-Path $here 'setup.iss')
if ($LASTEXITCODE -ne 0) { throw 'the Setup could not be built' }
$setup = Join-Path $root "release\S50.Gaming.Center.Setup.$version.exe"
"packed: $setup"
"sha256: $((Get-FileHash $setup -Algorithm SHA256).Hash)"