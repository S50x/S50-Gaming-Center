# Builds "S50 Gaming Center.exe" (source\launcher.c) with Microsoft C++. Without the compiler it says so and builds nothing.
param([string]$OutDir, [string]$Version)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = if (Test-Path $vswhere) { & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath }
if (-not $vs) { "no Microsoft C++ here: start app\S50.exe directly, GitHub builds the launcher"; return }
$tmp = Join-Path $OutDir 'launcher-build'; New-Item -ItemType Directory -Force $tmp | Out-Null
$nums = ($Version -replace '\.', ',') + ',0'
$bat = Join-Path $tmp 'build.cmd'
@"
@echo off
call "$vs\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
cd /d "$here"
rc /nologo /d VER_NUMS=$nums /d VER_TEXT=\"$Version\" /fo "$tmp\launcher.res" launcher.rc || exit /b 1
cl /nologo /W4 /WX /O2 /MT /GS /guard:cf /DUNICODE /D_UNICODE /Fo"$tmp\launcher.obj" /Fe"$tmp\launcher.exe" launcher.c "$tmp\launcher.res" /link /SUBSYSTEM:WINDOWS /GUARD:CF /CETCOMPAT /DYNAMICBASE /HIGHENTROPYVA /NXCOMPAT /DEPENDENTLOADFLAG:0x800 /MANIFEST:EMBED /MANIFESTINPUT:"$here\app.manifest" /MANIFESTUAC:NO user32.lib || exit /b 1
cl /nologo /W4 /WX /O2 /MT /LD /Fo"$tmp\probe.obj" /Fe"$tmp\probe.dll" tests\probe.c || exit /b 1
"@ | Set-Content $bat -Encoding ascii
& "$env:SystemRoot\System32\cmd.exe" /d /c "`"$bat`""
if ($LASTEXITCODE -ne 0) { throw 'the launcher could not be built' }
Copy-Item (Join-Path $tmp 'launcher.exe') (Join-Path $root 'S50 Gaming Center.exe') -Force
"built: $(Join-Path $root 'S50 Gaming Center.exe')"