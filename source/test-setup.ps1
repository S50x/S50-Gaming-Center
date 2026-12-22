# Installs the newest published S50, updates it with the Setup built here, and removes it. For GitHub's machine only.
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'this installs and removes S50: only for GitHub' }
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path); $dir = "$env:ProgramFiles\S50 Gaming Center"; $log = "$env:ProgramData\S50GamingCenter\log.txt"
$setup = (Get-ChildItem "$root\release\S50.Gaming.Center.Setup.*.exe").FullName; $new = [regex]::Match($setup, 'Setup\.(\d+\.\d+\.\d+)\.exe').Groups[1].Value
$repo = (Get-Content "$root\app\update.json" -Raw | ConvertFrom-Json).repo; $lines = @(); $failed = 0
function Show([string]$text, [bool]$pass) { if (-not $pass) { $script:failed++ }; $l = "$(if ($pass) { 'PASS' } else { 'FAIL' }) $text"; $l; $script:lines += $l }
function Wait-For([int]$sec, [scriptblock]$c) { for ($i = 0; $i -lt $sec * 2; $i++) { if (& $c) { return $true }; Start-Sleep -Milliseconds 500 }; $false }
function Install([string]$f) { $p = Start-Process $f '/VERYSILENT', '/SP-', '/NORESTART', '/SUPPRESSMSGBOXES' -PassThru; $null = $p.Handle; if (-not $p.WaitForExit(90000)) { $p.Kill(); return -1 }; $p.ExitCode }
function Running { Get-Process 'S50', 'S50 Gaming Center' -ErrorAction SilentlyContinue | Where-Object Path -like "$dir\*" }
function Starts([string]$v) { @(Select-String $log -Pattern "start v$([regex]::Escape($v))" -ErrorAction SilentlyContinue).Count }
Remove-Item "$env:ProgramData\S50GamingCenter" -Recurse -Force -ErrorAction SilentlyContinue      # left by test.ps1
$old = (Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -Headers @{ Authorization = "Bearer $env:GH_TOKEN" }).tag_name.TrimStart('v')
Invoke-WebRequest "https://github.com/$repo/releases/download/v$old/S50.Gaming.Center.Setup.$old.exe" -OutFile "$env:RUNNER_TEMP\old.exe"
Show "install $old" ((Install "$env:RUNNER_TEMP\old.exe") -eq 0 -and (Wait-For 30 { (Starts $old) -ge 1 }))
Start-Sleep 8; $before = @(Running).Id
Show "update $old to $new while it runs" ((Install $setup) -eq 0 -and (Wait-For 30 { (Starts $new) -ge 1 }))
Show 'the old one closed' ($before.Count -gt 0 -and -not (Get-Process -Id $before -ErrorAction SilentlyContinue))
Show 'S50 runs from app\S50.exe' (Wait-For 10 { @(Running).Path -contains "$dir\app\S50.exe" })
Show 'its window works' (Wait-For 20 { Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'" | Where-Object { $_.CommandLine -match 'S50GamingCenter' -and $_.CommandLine -match '--type=renderer' } })
Show 'settings were kept' (Wait-For 15 { Select-String $log -Pattern "after the update from $([regex]::Escape($old))" })
Show 'no old files beside the launcher' (-not (Test-Path "$dir\*.dll"))
Show 'the start task runs the launcher' (Wait-For 10 { (Get-ScheduledTask -TaskPath '\S50GamingCenter\' -TaskName Launch -ErrorAction SilentlyContinue).Actions.Execute -eq "$dir\S50 Gaming Center.exe" })
$n = Starts $new
Show "the next update can replace $new" ((Install $setup) -eq 0 -and (Wait-For 30 { (Starts $new) -gt $n }))
Start-Sleep 8; $p = Start-Process "$dir\unins000.exe" '/VERYSILENT', '/NORESTART', '/SUPPRESSMSGBOXES' -PassThru; $p.WaitForExit(60000) | Out-Null
Show 'uninstall closes and removes it' (Wait-For 30 { -not (Test-Path "$dir\S50 Gaming Center.exe") -and -not (Running) -and -not (Get-ScheduledTask -TaskPath '\S50GamingCenter\' -ErrorAction SilentlyContinue) })
$info = Get-Content $log -ErrorAction SilentlyContinue | Where-Object { $_ -match '^\d{4}-' -and $_ -notmatch 'drives:' } | Select-Object -Last 25; $info
if ($failed) { $lines += $info }
"$failed failed"; "::notice title=setup::" + ($lines -join '%0A'); exit [int]($failed -gt 0)