# Builds app\S50.exe with the C# compiler that ships with Windows (.NET Framework 4.8),
# and its launcher "S50 Gaming Center.exe" where Microsoft C++ is installed (launcher.ps1).
#   powershell -ExecutionPolicy Bypass -File source\build.ps1
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
Add-Type -AssemblyName System.Drawing

# ---- S50 emblem: cut-corner shield, MSI red / NVIDIA green / AMD orange corner accents
function P([single[]]$xy, [single]$k) {
    $pts = for ($i = 0; $i -lt $xy.Count; $i += 2) { New-Object System.Drawing.PointF ($xy[$i] * $k), ($xy[$i+1] * $k) }
    return ,[System.Drawing.PointF[]]$pts
}
function New-Frame([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
    $k = [single]($s / 40.0)
    $red = [System.Drawing.Color]::FromArgb(200, 16, 46)
    $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(17, 20, 25))), (P @(8,1, 39,1, 39,31, 31,39, 1,39, 1,9) $k))
    $pen = New-Object System.Drawing.Pen $red, ([single][Math]::Max(1, 2 * $k))
    $g.DrawPolygon($pen, (P @(8,1, 39,1, 39,31, 31,39, 1,39, 1,9) $k))
    $g.FillPolygon((New-Object System.Drawing.SolidBrush $red), (P @(3,37, 12,28, 17,28, 8,37) $k))
    $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(118, 185, 0))), (P @(27,3, 37,3, 37,13) $k))
    $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 77, 26))), (P @(37,25, 37,30, 30,37, 25,37) $k))
    $text = if ($s -le 20) { 'S' } else { 'S50' }
    $em = if ($s -le 20) { 26 } else { 15 }
    $f = New-Object System.Drawing.Font 'Segoe UI Semibold', ([single]($em * $k)), ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat; $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    $g.DrawString($text, $f, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF 0, ([single](0.5 * $k)), $s, $s), $sf)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    return ,$ms.ToArray()
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$frames = $sizes | % { ,(New-Frame $_) }
$ico = New-Object System.IO.MemoryStream; $w = New-Object System.IO.BinaryWriter $ico
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $frames[$i].Length
    $w.Write([byte]($(if ($s -ge 256) {0} else {$s}))); $w.Write([byte]($(if ($s -ge 256) {0} else {$s})))
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$len); $w.Write([uint32]$offset); $offset += $len
}
foreach ($fr in $frames) { $w.Write($fr) }
[IO.File]::WriteAllBytes((Join-Path $root 'app\s50.ico'), $ico.ToArray())
[IO.File]::WriteAllBytes((Join-Path $root 'app\ui\logo.png'), $frames[$sizes.IndexOf(128)])

# ---- compile
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fw  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $root 'app\S50.exe'
$wv  = Join-Path $root 'app\webview2'
& $csc /nologo /target:winexe /optimize+ "/out:$out" "/win32icon:$(Join-Path $root 'app\s50.ico')" "/win32manifest:$(Join-Path $here 'app.manifest')" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll /r:System.Xml.dll "/r:$fw\System.Web.Extensions.dll" `
    "/r:$wv\Microsoft.Web.WebView2.Core.dll" "/r:$wv\Microsoft.Web.WebView2.WinForms.dll" `
    (Join-Path $here 'S50.cs') (Join-Path $here 'Window.cs') (Join-Path $here 'Overlay.cs') (Join-Path $here 'Sensors.cs') (Join-Path $here 'Fans.cs') (Join-Path $here 'Nzxt.cs') (Join-Path $here 'Tasks.cs') (Join-Path $here 'Gaming.cs') (Join-Path $here 'History.cs') (Join-Path $here 'Health.cs') (Join-Path $here 'System.cs') (Join-Path $here 'Leftovers.cs') (Join-Path $here 'Xbox.cs') (Join-Path $here 'Popup.cs') (Join-Path $here 'Updater.cs') (Join-Path $here 'Safe.cs')
if ($LASTEXITCODE -ne 0) { throw "build failed" }
# the WebView2 dlls must sit next to the exe (or be found through the app config); copy them beside it
Copy-Item (Join-Path $wv '*.dll') (Join-Path $root 'app') -Force
"built: $out"
# up to 0.0.6 these were beside the launcher; an old launcher must not stay either
'S50 Gaming Center.exe', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll' | ForEach-Object { Join-Path $root $_ } | Where-Object { Test-Path $_ } | Remove-Item
$version = [regex]::Match([IO.File]::ReadAllText((Join-Path $here 'S50.cs')), 'Version = "(\d+\.\d+\.\d+)"').Groups[1].Value
$release = Join-Path $root 'release'; New-Item -ItemType Directory -Force $release | Out-Null
& (Join-Path $here 'launcher.ps1') -OutDir $release -Version $version
