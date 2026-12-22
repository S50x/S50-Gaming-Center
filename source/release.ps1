# Builds S50 and packs release\S50-Gaming-Center-<version>.zip, the file the updater looks for.
# Pushing a tag v<version> runs this on GitHub and publishes the zip. The version is App.Version in S50.cs.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
if (Get-Process 'S50 Gaming Center' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $root 'S50 Gaming Center.exe') -or -not $_.Path }) { throw 'S50 is running: close it first ("S50 Gaming Center.exe" --quit)' }
$version = [regex]::Match([IO.File]::ReadAllText((Join-Path $here 'S50.cs')), 'Version = "(\d+\.\d+\.\d+)"').Groups[1].Value
if (-not $version) { throw 'no version found' }
& (Join-Path $here 'build.ps1')
$out = Join-Path $root 'release'; New-Item -ItemType Directory -Force $out | Out-Null
$zip = Join-Path $out "S50-Gaming-Center-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$files = @('S50 Gaming Center.exe', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll', 'README.md', 'THIRD-PARTY.md') | ForEach-Object { Get-Item (Join-Path $root $_) }
$files += Get-ChildItem (Join-Path $root 'app') -Recurse -File
$z = [IO.Compression.ZipFile]::Open($zip, 'Create')
try { foreach ($f in $files) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $f.FullName.Substring($root.Length + 1).Replace('\', '/')) } } finally { $z.Dispose() }
"packed: $zip"
"sha256: $((Get-FileHash $zip -Algorithm SHA256).Hash)"
