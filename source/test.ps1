# Tests S50 after source\build.ps1. The launcher part starts a real S50 and only runs on GitHub (-Launcher).
param([switch]$Launcher)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path; $root = Split-Path -Parent $here
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('s50-test-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $tmp | Out-Null
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'; $wv = Join-Path $root 'app\webview2'; $failed = 0; $lines = @()
function Show([string]$text, [bool]$pass) {
    if (-not $pass) { $script:failed++ }
    $line = "$(if ($pass) { 'PASS' } else { 'FAIL' }) $text"; $line; $script:lines += $line
}
try {
    # ---- sign.ps1 with a throwaway key, in a copy with a pretend GitHub
    $approval = @()
    if ($PSVersionTable.PSVersion.Major -ge 7) {
        $copy = "$tmp\copy"; New-Item -ItemType Directory "$copy\source", "$copy\app" | Out-Null; $kf = "$tmp\key\k.pem"
        Copy-Item "$here\sign.ps1" "$copy\source"; Copy-Item "$root\app\update.json" "$copy\app"; [IO.File]::WriteAllText("$copy\source\UpdateKey.cs", 'Modulus = "";')
        git init -q --bare "$tmp\hub"; git init -q -b main $copy; git -C $copy config user.name t; git -C $copy config user.email t@example.invalid; git -C $copy remote add origin "$tmp\hub"
        git -C $copy add -A 2>$null; git -C $copy commit -q -m a; git -C $copy tag -a v9.0.9 -m t; git -C $copy push -q origin main v9.0.9
        function Read-Host { param($a, [switch]$AsSecureString) ConvertTo-SecureString $global:S50TestPass -AsPlainText -Force }
        function Invoke-WebRequest { param($Uri, $OutFile) [IO.File]::WriteAllText($OutFile, 'pretend setup') }
        $global:S50TestPass = 'short'; $r = try { & "$copy\source\sign.ps1" new -KeyFile $kf | Out-Null; 'made' } catch { "$_" }
        Show 'sign: a short passphrase makes no key' ($r -match 'too short' -and -not (Test-Path $kf))
        $global:S50TestPass = [guid]::NewGuid().ToString(); & "$copy\source\sign.ps1" new -KeyFile $kf | Out-Null
        Show 'sign: the key file is encrypted' ((Get-Content $kf -Raw) -match 'BEGIN ENCRYPTED PRIVATE KEY')
        $r = try { & "$copy\source\sign.ps1" new -KeyFile $kf | Out-Null; 'made' } catch { "$_" }
        Show 'sign: a key is never replaced' ($r -match 'a key already')
        Show 'sign: check accepts the right key' ("$(& "$copy\source\sign.ps1" check -KeyFile $kf)" -match '^OK')
        & "$copy\source\sign.ps1" sign 9.0.9 -KeyFile $kf | Out-Null
        $sig = Get-Content "$copy\updates\9.0.9.sig" -Raw -ErrorAction SilentlyContinue; $mod = [regex]::Match([IO.File]::ReadAllText("$copy\source\UpdateKey.cs"), '"(.+)"').Groups[1].Value
        Show 'sign: the approval reaches GitHub' ("$(git -C "$tmp\hub" show main:updates/9.0.9.sig)".Trim() -eq "$sig".Trim() -and $sig)
        if ($sig) { $approval = '9.0.9', (Get-FileHash -InputStream ([IO.MemoryStream]::new([Text.Encoding]::ASCII.GetBytes('pretend setup')))).Hash, $sig.Trim(), $mod }
        $global:S50TestPass = 'a wrong passphrase'; $r = try { & "$copy\source\sign.ps1" sign 9.0.9 -KeyFile $kf | Out-Null; 'signed' } catch { "$_" }
        Show 'sign: a wrong passphrase approves nothing' ($r -ne 'signed')
        git -C $copy commit -q --allow-empty -m evil; git -C $copy tag -f -a v9.0.9 -m t 2>$null | Out-Null; git -C $copy push -q -f origin v9.0.9; git -C $copy tag -f v9.0.9 HEAD~1 -a -m t 2>$null | Out-Null
        $r = try { & "$copy\source\sign.ps1" sign 9.0.9 -KeyFile $kf | Out-Null; 'signed' } catch { "$_" }
        Show 'sign: a version swapped on GitHub is not approved' ($r -match 'not the version made on this PC')
        Remove-Item function:Read-Host, function:Invoke-WebRequest
    }
    # ---- the program's own checks
    Copy-Item "$wv\*.dll" $tmp
    & "$fw\csc.exe" /nologo /main:Tests "/out:$tmp\tests.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll "/r:$fw\System.Web.Extensions.dll" "/r:$wv\Microsoft.Web.WebView2.Core.dll" "/r:$wv\Microsoft.Web.WebView2.WinForms.dll" (Get-ChildItem "$here\*.cs").FullName "$here\tests\Tests.cs"
    New-Item -ItemType Directory "$tmp\work" | Out-Null
    $out = & "$tmp\tests.exe" "$tmp\work" @approval; $out
    Show "program: $(@($out)[-1])" ($LASTEXITCODE -eq 0)

    # ---- the launcher against a planted library
    if ($Launcher) {
        $exe = Join-Path $root 'S50 Gaming Center.exe'; $app = Join-Path $root 'app\S50.exe'; $mark = "$tmp\loaded.txt"; $dll = Join-Path $root 'release\launcher-build\probe.dll'
        $bad = @{ COR_ENABLE_PROFILING = '1'; COR_PROFILER = '{11111111-2222-3333-4444-555555555555}'; COR_PROFILER_PATH = $dll; COR_PROFILER_PATH_64 = $dll }
        $env:S50_PROBE = $mark
        function Loaded { $r = (Test-Path $mark) -and [Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($mark)) -match 'S50\.exe'; if (Test-Path $mark) { Remove-Item $mark }; $r }
        foreach ($k in $bad.Keys) { Set-Item "env:$k" $bad[$k] }
        Start-Process $app '--quit' -Wait; Show 'launcher: without it the planted library is loaded (the attack is real)' (Loaded)
        Start-Process $exe '--no-elevate'; Start-Sleep 12
        $p = Get-Process S50 -ErrorAction SilentlyContinue | Where-Object Path -eq $app
        Show 'launcher: S50 starts and stays open' ([bool]$p)
        Show 'launcher: the planted library is not loaded' (-not (Loaded))
        Start-Process $exe '--quit' -Wait; $gone = if ($p) { $p.WaitForExit(15000) } else { $false }
        Show 'launcher: passes --quit on and S50 closes' $gone
        foreach ($k in $bad.Keys) { Remove-Item "env:$k" }
        $p = Start-Process $app '--no-elevate' -PassThru; $null = $p.Handle; $m = $null
        foreach ($i in 1..100) { if ([Threading.Mutex]::TryOpenExisting('S50GamingCenter.Single', [ref]$m)) { $m.Dispose(); break }; Start-Sleep -Milliseconds 50 }
        Start-Process $app '--quit' -Wait; Show 'a close order sent while S50 is starting is not lost' ($p.WaitForExit(15000))
        # .NET also reads such settings from the user's registry, which any program can write
        $reg = 'HKCU:\Software\Microsoft\.NETFramework'; New-Item $reg -Force | Out-Null
        $far = '..\..\..\..\S50Probe\probe.dll'; New-Item -ItemType Directory -Force 'C:\S50Probe' | Out-Null; Copy-Item $dll 'C:\S50Probe'   # seen from the .NET folder
        $tries = [ordered]@{
            'profiler'     = @{ COR_ENABLE_PROFILING = 1; COR_PROFILER = $bad.COR_PROFILER; COR_PROFILER_PATH = $dll; COR_PROFILER_PATH_64 = $dll }
            'compiler'     = @{ JitName = $dll }
            'compiler 2'   = @{ AltJit = '*'; AltJitNgen = '*'; AltJitName = $dll }
            'compiler 3'   = @{ AltJit = '*'; AltJitNgen = '*'; AltJitName = $far; JitName = $far }
            'other .NET'   = @{ InstallRoot = "$tmp\fake\"; Version = 'v4.0.30319' }
            'app manager'  = @{ APPDOMAIN_MANAGER_ASM = 'probe, Version=1.0.0.0'; APPDOMAIN_MANAGER_TYPE = 'Probe'; DEVPATH = $tmp }
        }
        foreach ($t in $tries.Keys) {
            foreach ($v in $tries[$t].Keys) { Set-ItemProperty $reg $v $tries[$t][$v] }
            $p = Start-Process $app '--quit' -PassThru; $null = $p.Handle; $ended = $p.WaitForExit(8000); if (-not $ended) { $p.Kill() }
            $lines += "INFO registry $t, without the launcher: library loaded $(Loaded), normal end $($ended -and $p.ExitCode -eq 0)"
            Start-Process $exe '--no-elevate'; Start-Sleep 5
            $p = Get-Process S50 -ErrorAction SilentlyContinue | Where-Object Path -eq $app | Select-Object -First 1
            $up = [bool]$p -and [bool]($p.Modules | Where-Object ModuleName -eq 'clr.dll' | Where-Object FileName -like "$env:SystemRoot\Microsoft.NET\*")
            Start-Process $exe '--quit' -Wait; $gone = if ($p) { $p.WaitForExit(15000) } else { $false }
            Show "launcher: registry $t has no effect" ($up -and $gone -and -not (Loaded))
            foreach ($v in $tries[$t].Keys) { Remove-ItemProperty $reg $v -ErrorAction SilentlyContinue }
        }
        $i = (Get-Item $exe).VersionInfo; Show "launcher: version $($i.FileVersion)" ($i.FileVersion -match '^\d+\.\d+\.\d+$')
        Get-Content "$env:ProgramData\S50GamingCenter\log.txt" -ErrorAction SilentlyContinue | Where-Object { $_ -match '^\d{4}-' } | Select-Object -First 12
    }
} finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
"$failed failed"; if ($env:GITHUB_ACTIONS) { "::notice title=tests::" + ($lines -join '%0A') }   # one note: GitHub keeps only 10
exit [int]($failed -gt 0)